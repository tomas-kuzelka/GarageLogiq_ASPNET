# Vývojové diagramy algoritmů a pipeline (Flowcharts) – GarageLogiq

Tento dokument detailně rozkresluje klíčové rozhodovací procesy a algoritmy v aplikaci **GarageLogiq**:
1. **Průchod HTTP požadavku přes middleware, CQRS dekorátory a mapování chyb RFC 9457**
2. **Doménový algoritmus výpočtu spotřeby metodou „plná–plná“ (`FuelConsumptionCalculator`)**
3. **Křížová validace časové osy stavu tachometru (`OdometerTimelineValidator`)**
4. **Vícevrstvá bezpečnostní validace nahrávaných příloh (`FileSignatureValidator`)**

---

## 1. Zpracování HTTP požadavku, CQRS dekorátory a RFC 9457 `ProblemDetails`

Každý požadavek prochází deterministickým řetězcem zabezpečení, logování a validace. Očekávané chyby nikdy nevyhazují výjimky, ale vracejí typovaný objekt `Result`, který API vrstva převádí na standardizovanou odpověď `ProblemDetails`.

```mermaid
flowchart TD
    Start(["Příchozí HTTP požadavek klienta"]) --> RateLimit{"Překročen Rate Limit? (AuthEndpoints politika)"}
    RateLimit -- "Ano" --> Resp429["HTTP 429 Too Many Requests"]
    RateLimit -- "Ne" --> AuthCheck{"Vyžaduje endpoint autentizaci / roli?"}

    AuthCheck -- "Chybí nebo neplatný JWT" --> Resp401["HTTP 401 Unauthorized"]
    AuthCheck -- "Chybí role Admin" --> Resp403["HTTP 403 Forbidden"]
    AuthCheck -- "OK (nebo veřejný endpoint)" --> Endpoint["Minimal API Endpoint (/api/v1/...)"]

    Endpoint --> LogDec["CommandLoggingDecorator / QueryLoggingDecorator (Serilog časování a kontext)"]
    LogDec --> ValDec{"CommandValidationDecorator (FluentValidation pravidla)"}

    ValDec -- "Nevalidní vstup" --> ValErr["Result.Failure(ValidationError)"]
    ValDec -- "Validní vstup" --> Handler["Konkrétní Command / Query Handler"]

    Handler --> AccessCheck{"Kontrola přístupu k vozidlu (IVehicleAccessService)"}
    AccessCheck -- "Cizí nebo neexistující vozidlo" --> NotFoundErr["Result.Failure(ErrorType.NotFound) [Anti-IDOR ochrana]"]
    AccessCheck -- "Zápis do archivovaného vozu" --> ConflictErr["Result.Failure(ErrorType.Conflict)"]
    AccessCheck -- "Oprávněn" --> DomainLogic{"Doménové invarianty a uložení přes ApplicationDbContext"}

    DomainLogic -- "Nečekaná infrastrukturní výjimka" --> GlobalEx["GlobalExceptionHandler (zalogování + skrytí interních detailů)"]
    GlobalEx --> Resp500["HTTP 500 Internal Server Error (ProblemDetails + traceId)"]

    DomainLogic -- "Doménová chyba (Result.IsFailure)" --> MapProblem["ApiResults.Problem(Result.Error)"]
    ValErr --> MapProblem
    NotFoundErr --> MapProblem
    ConflictErr --> MapProblem

    MapProblem --> Resp4xx["HTTP 400 / 401 / 403 / 404 / 409 (RFC 9457 ProblemDetails JSON)"]
    DomainLogic -- "Úspěch (Result.IsSuccess)" --> Resp2xx(["HTTP 200 OK / 201 Created / 204 No Content"])
```

---

## 2. Výpočet spotřeby paliva metodou „plná–plná“ (`FuelConsumptionCalculator`)

Jednotlivé natankované množství samo o sobě neurčuje spotřebu, dokud nádrž není znovu doplněna do plna. Algoritmus proto nejdříve rozdělí záznamy podle druhu paliva (pro plnou podporu bi-fuel LPG/CNG a Plug-in Hybridů) a v chronologickém pořadí kumuluje částečná dotankování až do nejbližší plné nádrže.

```mermaid
flowchart TD
    Start(["Vstup: Všechny záznamy tankování vozidla"]) --> GroupFuel["Rozdělení záznamů do nezávislých skupin podle FuelType (např. Petrol vs. Electric)"]
    GroupFuel --> SortChrono["Seřazení skupiny chronologicky podle (OccurredAtUtc, Odometer)"]
    SortChrono --> InitVars["Inicializace: anchorOdometer = null, pendingQuantity = 0"]
    InitVars --> NextRecord{"Existuje další záznam v řadě?"}

    NextRecord -- "Ne (konec skupiny)" --> Done(["Konec přepočtu spotřeby"])
    NextRecord -- "Ano" --> HasAnchor{"Máme platnou kotvu předchozí plné nádrže? (anchorOdometer != null)"}

    HasAnchor -- "Ne (první záznam nebo po výpadku)" --> FirstFull{"Je aktuální tankování do plna? (IsFullTank == true)"}
    FirstFull -- "Ano" --> SetInitialAnchor["Nastavit anchorOdometer = Odometer, pendingQuantity = 0, Spotřeba = null"]
    FirstFull -- "Ne" --> KeepNull["Ponechat anchorOdometer = null, Spotřeba = null"]
    SetInitialAnchor --> NextRecord
    KeepNull --> NextRecord

    HasAnchor -- "Ano" --> MissedCheck{"Chybí předchozí tankování? (MissedPreviousFueling == true)"}
    MissedCheck -- "Ano (přerušení řady)" --> ResetChain{"Je tento záznam do plna? (IsFullTank == true)"}
    ResetChain -- "Ano" --> NewAnchorAfterMiss["Nová kotva: anchorOdometer = Odometer, pendingQuantity = 0, Spotřeba = null"]
    ResetChain -- "Ne" --> DropAnchor["Zrušit kotvu: anchorOdometer = null, pendingQuantity = 0, Spotřeba = null"]
    NewAnchorAfterMiss --> NextRecord
    DropAnchor --> NextRecord

    MissedCheck -- "Ne (souvislá řada)" --> Accumulate["Přičíst množství: pendingQuantity += Quantity"]
    Accumulate --> IsFullNow{"Je aktuální tankování do plna? (IsFullTank == true)"}

    IsFullNow -- "Ne (částečné dotankování)" --> PartialSave["Uložit Spotřeba = null (množství zůstává v pendingQuantity pro příští plnou nádrž)"]
    PartialSave --> NextRecord

    IsFullNow -- "Ano (uzavření intervalu plná–plná)" --> CalcDist["Vypočítat ujetou vzdálenost: distanceKm = Odometer - anchorOdometer"]
    CalcDist --> ValidDist{"Je distanceKm kladná (větší než 0)?"}
    ValidDist -- "Ne (stejný stav tachometru)" --> ZeroDist["Spotřeba = null, anchorOdometer = Odometer, pendingQuantity = 0"]
    ValidDist -- "Ano" --> ComputeRate["Spotřeba = Round((pendingQuantity / distanceKm) * 100, 2)"]
    ComputeRate --> AdvanceAnchor["Posunout kotvu: anchorOdometer = Odometer, vynulovat pendingQuantity = 0"]
    ZeroDist --> NextRecord
    AdvanceAnchor --> NextRecord
```

---

## 3. Křížová validace časové osy tachometru (`OdometerTimelineService`)

Při vkládání i zpětné editaci tankování (`DateTimeOffset`) nebo servisu (`DateOnly`) musí stav tachometru tvořit neklesající posloupnost napříč oběma typy záznamů.

```mermaid
flowchart TD
    Start(["Kandidátní záznam: (Datum/Čas, CandidateOdometer)"]) --> CheckInitial{"Je CandidateOdometer ≥ Vehicle.InitialOdometer?"}
    CheckInitial -- "Ne" --> ErrBelowInit["Chyba: Stav tachometru je nižší než počáteční stav vozidla"]

    CheckInitial -- "Ano" --> QueryBounds["Dotaz do DB (s vyloučením právě upravovaného ID): nalezení nejbližšího dřívějšího a pozdějšího záznamu napříč Tankováním i Servisy"]
    QueryBounds --> CheckLower{"Existuje dřívější záznam (LowerBound)?"}

    CheckLower -- "Ano" --> CompareLower{"Je CandidateOdometer ≥ LowerBound.Kilometers?"}
    CompareLower -- "Ne" --> ErrLower["Chyba: Tachometr je nižší než dřívější historický záznam"]
    CompareLower -- "Ano" --> CheckUpper{"Existuje pozdější záznam (UpperBound)?"}
    CheckLower -- "Ne" --> CheckUpper

    CheckUpper -- "Ano" --> CompareUpper{"Je CandidateOdometer ≤ UpperBound.Kilometers?"}
    CompareUpper -- "Ne" --> ErrUpper["Chyba: Tachometr převyšuje chronologicky novější záznam"]
    CompareUpper -- "Ano" --> Valid["Časová osa je konzistentní (Result.Success)"]
    CheckUpper -- "Ne" --> Valid

    Valid --> SaveAndSync["Uložení záznamu a synchronizace Vehicle.CurrentOdometer = Max(Initial, MaxFueling, MaxMaintenance)"]
```

---

## 4. Vícevrstvá bezpečnostní kontrola nahrávaných příloh (`FileSignatureValidator`)

Chrání server před podvrženými spustitelnými soubory (např. `.exe` nebo `.html` přejmenovaný na `.jpg`), zahlcením disku i útoky typu **Path Traversal**.

```mermaid
flowchart TD
    Start(["Nahrávaný soubor (FileName, ContentStream, SizeBytes)"]) --> CheckSize{"Je velikost v povoleném rozsahu (1 B až 10 MB)?"}
    CheckSize -- "Ne" --> RejectSize["Odmítnuto: Attachment.EmptyFile nebo Attachment.FileTooLarge"]

    CheckSize -- "Ano" --> CheckExt{"Má soubor povolenou příponu? (.pdf, .jpg, .jpeg, .png, .webp)"}
    CheckExt -- "Ne" --> RejectExt["Odmítnuto: Attachment.UnsupportedExtension"]

    CheckExt -- "Ano" --> ReadMagic["Načtení prvních 16 bajtů binární hlavičky ze streamu"]
    ReadMagic --> MatchMagic{"Odpovídají binární magic bytes deklarované příponě? (%PDF-, FF D8 FF, PNG, RIFF..WEBP)"}
    MatchMagic -- "Ne (podvržený obsah!)" --> RejectMagic["Odmítnuto: Attachment.InvalidFileSignature"]

    MatchMagic -- "Ano" --> GenKey["Vygenerování bezpečného StorageKey: {vehicleId}/{yyyy}/{MM}/{uuidv7}{ext} (původní název se na disku nepoužije)"]
    GenKey --> PathGuard{"Kontrola kanonické cesty (začíná GetFullPath kořenem úložiště mimo wwwroot?)"}
    PathGuard -- "Ne (pokus o Path Traversal)" --> RejectTraversal["Bezpečnostní výjimka: přístup mimo úložiště zablokován"]

    PathGuard -- "Ano" --> WriteDisk["Zápis binárního streamu na disk přes IFileStorage"]
    WriteDisk --> SaveDb{"Uložení metadat Attachment do PostgreSQL"}
    SaveDb -- "Selhání DB" --> Compensate["Kompenzační smazání souboru z disku (DeleteIfExistsAsync)"]
    SaveDb -- "Úspěch" --> Created(["HTTP 201 Created (vrácena metadata přílohy)"])
```
