# Sekvenční diagramy (Sequence Diagrams) – GarageLogiq

Tento dokument zachycuje časovou posloupnost volání mezi klientem, Minimal API endpointy, CQRS pipeline, doménovým modelem a infrastrukturou ve čtyřech klíčových scénářích:
1. **Registrace, potvrzení e-mailu, přihlášení a rotace Refresh Tokenu s Reuse Detection**
2. **Zpětný zápis tankování v cizí měně (`EUR`) a přepočet spotřeby „plná–plná“**
3. **Zápis položkového servisu provázaného s opakující se upomínkou (`CompletedReminderId`)**
4. **Bezpečné nahrání přílohy (`magic bytes`) a post-commit úklid přes `DomainEventsInterceptor`**

---

## 1. Autentizační tok a rotace Refresh Tokenu (vč. Reuse Detection)

Zachycuje kompletní bezpečnostní cyklus uživatele: hashování hesla pomocí `PBKDF2-HMAC-SHA512`, potvrzení e-mailu přes `SHA-256` jednorázový token, vydání krátkodobého JWT a ochranu proti zneužití odcizeného refresh tokenu.

```mermaid
sequenceDiagram
    autonumber
    actor Client as REST Klient
    participant Api as AuthEndpoints + RateLimiter
    participant Handler as Auth CommandHandlers
    participant Crypto as PasswordHasher + TokenProvider
    participant Domain as User + RefreshToken
    participant Db as PostgreSQL (ApplicationDbContext)
    participant Mail as IEmailSender

    Note over Client,Mail: Fáze A – Registrace a odeslání potvrzovacího tokenu
    Client->>Api: POST /api/v1/auth/register (email, password, displayName)
    Api->>Handler: RegisterUserCommand
    Handler->>Crypto: HashPassword(password) [PBKDF2-SHA512, 210k iterací]
    Handler->>Domain: User.Register(...) + IssueActionToken(EmailConfirmation)
    Handler->>Db: SaveChangesAsync()
    Handler->>Mail: SendEmailConfirmationAsync(email, rawToken)
    Handler-->>Api: Result.Success(UserId)
    Api-->>Client: 201 Created

    Note over Client,Mail: Fáze B – Potvrzení e-mailové adresy
    Client->>Api: POST /api/v1/auth/confirm-email (email, rawToken)
    Api->>Handler: ConfirmEmailCommand
    Handler->>Crypto: ComputeSha256Hash(rawToken)
    Handler->>Db: Načtení User + UserActionTokens
    Handler->>Domain: token.MarkAsUsed(nowUtc) + user.ConfirmEmail()
    Handler->>Db: SaveChangesAsync()
    Api-->>Client: 204 No Content

    Note over Client,Mail: Fáze C – Přihlášení a vydání páru tokenů
    Client->>Api: POST /api/v1/auth/login (email, password)
    Api->>Handler: LoginUserCommand
    Handler->>Db: Načtení User podle e-mailu
    Handler->>Crypto: VerifyPassword(password, user.PasswordHash)
    Handler->>Crypto: GenerateAccessToken(user) + GenerateRefreshToken()
    Handler->>Domain: user.RecordLogin(nowUtc) + user.IssueRefreshToken(sha256Hash, +7 dní)
    Handler->>Db: SaveChangesAsync()
    Api-->>Client: 200 OK (accessToken [15 min], refreshToken [7 dní])

    Note over Client,Mail: Fáze D – Obnova relace a detekce zneužití (Reuse Detection)
    Client->>Api: POST /api/v1/auth/refresh (refreshToken)
    Api->>Handler: RefreshTokenCommand
    Handler->>Crypto: ComputeSha256Hash(refreshToken)
    Handler->>Db: Vyhledání User s daným RefreshTokenem

    alt Token je aktivní (platný a dosud nerotovaný)
        Handler->>Crypto: Nový JWT + nový RefreshToken
        Handler->>Domain: newToken = user.IssueRefreshToken(...)
        Handler->>Domain: oldToken.Revoke(nowUtc, replacedByTokenId: newToken.Id)
        Handler->>Db: SaveChangesAsync()
        Api-->>Client: 200 OK (nový accessToken, nový refreshToken)
    else Token byl již dříve rotován (Token Reuse Attack!)
        Handler->>Domain: user.RevokeAllRefreshTokens(nowUtc)
        Handler->>Db: SaveChangesAsync()
        Api-->>Client: 401 Unauthorized (RFC 9457 ProblemDetails: Auth.InvalidRefreshToken)
    end
```

---

## 2. Zpětný zápis tankování v cizí měně a přepočet spotřeby „plná–plná“

Ukazuje, jak aplikace umožňuje zpětně dopsat starší účtenku (např. z dovolené v `EUR`), zkontroluje neklesající stav tachometru napříč tankováním i servisy a následně přepočítá navazující intervaly spotřeby metodou **plná–plná**.

```mermaid
sequenceDiagram
    autonumber
    actor Client as REST Klient
    participant Api as FuelingEndpoints
    participant Pipe as Logging + Validation Decorators
    participant Handler as RecordFuelingCommandHandler
    participant Access as IVehicleAccessService
    participant Timeline as IOdometerTimelineService
    participant Calc as FuelConsumptionCalculator
    participant Db as PostgreSQL (ApplicationDbContext)

    Client->>Api: POST /api/v1/vehicles/{id}/fuelings (OccurredAtUtc, Odometer, EUR, BaseAmount CZK, IsFullTank)
    Api->>Pipe: Handle(RecordFuelingCommand)
    Pipe->>Pipe: FluentValidation kontrola vstupu
    Pipe->>Handler: Handle(command)

    Handler->>Access: AuthorizeAsync(vehicleId, VehicleAccessLevel.Write)
    Access->>Db: Načtení Vehicle a ověření OwnerId == CurrentUser.UserId
    Access-->>Handler: Result(Vehicle) [nebo 404 anti-IDOR / 409 Archived]

    Handler->>Handler: CostEntry.Create(originalAmount, EUR, baseAmountCzk, vehicle.BaseCurrency)
    Handler->>Timeline: ValidateFuelingOdometerAsync(vehicle, occurredAtUtc, candidateOdometer)
    Timeline->>Db: Dotaz na nejbližší nižší a vyšší záznam v tankování i servisech
    Timeline->>Timeline: OdometerTimelineValidator.Validate(candidate, initial, bounds)
    Timeline-->>Handler: Result.Success()

    Handler->>Db: Načtení celé historie tankování daného vozidla
    Handler->>Calc: RecalculateAll(chronologicky seřazené záznamy včetně nového)
    Note right of Calc: Přepočítá spotřebu na 100 km u nového i navazujících plných tankování stejného paliva

    Handler->>Timeline: SyncVehicleCurrentOdometerAsync(vehicle)
    Handler->>Db: SaveChangesAsync() [atomická transakce]
    Handler-->>Pipe: Result(FuelingResponse)
    Pipe-->>Api: Result(FuelingResponse)
    Api-->>Client: 201 Created (včetně vypočtené spotřeby l/100km)
```

---

## 3. Položkový servis s atomickým splněním a přeplánováním upomínky

Při zadání servisního záznamu (např. *Výměna oleje a filtrů*) s vyplněným `CompletedReminderId` systém v jedné transakci uloží rozpis náhradních dílů a práce, označí upomínku jako splněnou a u opakujícího se intervalu automaticky založí upomínku pro příští cyklus.

```mermaid
sequenceDiagram
    autonumber
    actor Client as REST Klient
    participant Api as MaintenanceEndpoints
    participant Handler as CreateMaintenanceCommandHandler
    participant Access as IVehicleAccessService
    participant Timeline as IOdometerTimelineService
    participant Maint as MaintenanceRecord + Items
    participant Rem as MaintenanceReminder
    participant Db as PostgreSQL (ApplicationDbContext)

    Client->>Api: POST /api/v1/vehicles/{id}/maintenance (PerformedOn, Odometer, Items[], CompletedReminderId)
    Api->>Handler: CreateMaintenanceCommand
    Handler->>Access: AuthorizeAsync(vehicleId, VehicleAccessLevel.Write)
    Access-->>Handler: Result(Vehicle)

    Handler->>Timeline: ValidateMaintenanceOdometerAsync(vehicle, performedOn, odometer)
    Timeline-->>Handler: Result.Success()

    Handler->>Maint: MaintenanceRecord.Create(...) + ReplaceItems(Items[])
    Note right of Maint: Součet položek dílů a práce automaticky určí celkovou částku záznamu

    Handler->>Db: Načtení MaintenanceReminder podle CompletedReminderId
    Handler->>Rem: reminder.Complete(nowUtc, performedOn, odometer, record.Id)
    Rem-->>Handler: Result(nextCycleReminder) [nový termín +12 měsíců / +15 000 km]

    Handler->>Db: Add(maintenanceRecord) + Add(nextCycleReminder)
    Handler->>Timeline: SyncVehicleCurrentOdometerAsync(vehicle)
    Handler->>Db: SaveChangesAsync() [vše uloženo v jediné DB transakci]
    Handler-->>Api: Result(MaintenanceResponse)
    Api-->>Client: 201 Created
```

---

## 4. Nahrání přílohy (`magic bytes`) a post-commit úklid přes doménové události

Zobrazuje dvoufázovou ochranu souborového úložiště:
1. Při nahrávání se kontrolují skutečné binární hlavičky souboru (**magic bytes**) a v případě selhání DB transakce proběhne kompenzační smazání souboru.
2. Při mazání vozidla (nebo záznamu či přílohy) `DomainEventsInterceptor` zachytí doménovou událost v `SavingChangesAsync` **před** odpojením mazané entity z `ChangeTrackeru` a fyzické soubory smaže až v `SavedChangesAsync` **po úspěšném DB commitu**.

```mermaid
sequenceDiagram
    autonumber
    actor Client as REST Klient
    participant Api as Attachment / Vehicle Endpoints
    participant Handler as CommandHandler
    participant Sig as FileSignatureValidator
    participant Disk as LocalDiskFileStorage
    participant Inter as DomainEventsInterceptor
    participant Db as PostgreSQL
    participant Clean as StorageCleanupEventHandler

    Note over Client,Clean: Část 1 – Bezpečné nahrání přílohy (Multipart Upload)
    Client->>Api: POST /api/v1/vehicles/{id}/attachments (multipart/form-data)
    Api->>Handler: UploadAttachmentCommand
    Handler->>Sig: ValidateHeader(fileName, prvních 16 bajtů, sizeBytes)
    Sig-->>Handler: VerifiedAttachmentFormat (PDF / JPEG / PNG / WebP)
    Handler->>Disk: SaveAsync(storageKey, fileStream) [mimo wwwroot]
    Handler->>Db: Add(Attachment) + SaveChangesAsync()
    alt Uložení metadat v DB uspělo
        Api-->>Client: 201 Created (AttachmentResponse)
    else Selhání DB při ukládání metadat
        Handler->>Disk: DeleteIfExistsAsync(storageKey) [kompenzační úklid]
        Api-->>Client: 500 ProblemDetails
    end

    Note over Client,Clean: Část 2 – Smazání vozidla a post-commit úklid souborů
    Client->>Api: DELETE /api/v1/vehicles/{id}
    Api->>Handler: DeleteVehicleCommand
    Handler->>Db: Načtení Vehicle + seznam StorageKeys všech jeho příloh
    Handler->>Handler: vehicle.MarkAsDeleted(storageKeys) [vystaví VehicleDeletedDomainEvent]
    Handler->>Db: Remove(vehicle) + SaveChangesAsync()
    Db->>Inter: SavingChangesAsync()
    Note right of Inter: Posbírá VehicleDeletedDomainEvent dříve, než EF Core odpojí mazanou entitu
    Inter->>Db: COMMIT SQL DELETE (kaskádově smaže záznamy v PostgreSQL)
    Db->>Inter: SavedChangesAsync() [po úspěšném DB commitu]
    Inter->>Clean: Dispatch(VehicleDeletedDomainEvent)
    loop Pro každý StorageKey smazaného vozidla
        Clean->>Disk: DeleteIfExistsAsync(storageKey)
    end
    Api-->>Client: 204 No Content
```
