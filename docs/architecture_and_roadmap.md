# GarageLogiq – Finální architektonický návrh a postup vývoje

Tento dokument zachycuje kompletní, odsouhlasený návrh architektury, technologického stacku, doménových pravidel, návrhových vzorů a iterativního postupu vývoje pro backendovou aplikaci **GarageLogiq** (evidence vozidel, tankování/nabíjení, údržby, příloh a provozních nákladů). Funkční pohled aktérů a případů užití je popsán v navazujícím dokumentu [Use Case diagram a katalog případů užití](./use_case_diagram.md).

> [!IMPORTANT]
> **Hlavní filozofie návrhu („Scalable Clean Monolith“):** Aplikace je navržena bez umělých kapacitních stropů s důrazem na čistotu kódu, testovatelnost a budoucí rozšiřitelnost. Staví na **Clean Architecture s bohatým doménovým modelem (Tactical DDD) a lehkým CQRS** nad PostgreSQL – vyhýbá se předčasné distribuované složitosti, ale díky čistým abstrakcím (`IVehicleAccessService`, `IFileStorage`, `IEmailSender`), databázovým indexům a oddělení čtení od zápisu umožňuje plynulý růst.

---

## 1. Technologický stack a konvence řešení

| Oblast | Zvolená technologie | Odůvodnění volby |
| :--- | :--- | :--- |
| **Runtime & Jazyk** | **.NET 10 LTS (`net10.0`) / C# 14** (`global.json`) | Long-Term Support verze s dlouhodobou podporou, špičkovým výkonem a nativním `Guid.CreateVersion7()`. Soubor `global.json` připne `.NET 10 SDK` pro deterministický build. |
| **HTTP vrstva** | **ASP.NET Core Minimal APIs** (`IEndpointGroup` + `TypedResults`) | Nižší režie než tradiční Controllers, silná typová kontrola návratových stavů při kompilaci a 100% přesná generace OpenAPI schématu přímo ze signatur metod. |
| **API dokumentace** | **`Microsoft.AspNetCore.OpenApi` + Scalar UI** | Současný standard v moderním .NET ekosystému nahrazující Swashbuckle, s pohodlnou podporou testování JWT Bearer tokenů i multipart uploadů. |
| **Databáze & ORM** | **PostgreSQL (`:5432`) + EF Core 10 (`Npgsql`) + `EFCore.NamingConventions`** | Vysoký výkon, migrace, efektivní LINQ projekce pro čtení a doménové mapování (`ComplexProperty`, privátní kolekce) s idiomatickou PostgreSQL konvencí `snake_case`. |
| **Tajemství & Konfigurace** | **`dotnet user-secrets` + Options Pattern (`ValidateOnStart`)** | Přihlašovací údaje k lokální PostgreSQL a JWT klíče zůstávají bezpečně mimo Git; neplatná konfigurace zastaví start aplikace okamžitě (*Fail-Fast*). |
| **Autentizace & Role** | **JWT Bearer + rotační Refresh Token v DB + Policy Authorization (`User`, `Admin`)** | Univerzální zabezpečení pro libovolného REST klienta (SPA, mobilní app, CLI), doplněné o potvrzení e-mailu a obnovu hesla přes `IEmailSender`. |
| **Validace & Chyby** | **FluentValidation + Result Pattern + RFC 9457 (`ProblemDetails`)** | Jednotné oddělení vstupní validace od doménových pravidel a mezinárodně standardizovaný JSON formát chybových odpovědí vč. `traceId`. |
| **Soubory & E-maily** | **Abstrakce `IFileStorage` a `IEmailSender`** | V `Development` režimu ukládání příloh bezpečně na lokální disk (mimo `wwwroot`) a výpis e-mailových odkazů do strukturovaného logu; v produkci snadná výměna za S3/Blob Storage a SMTP/SendGrid bez zásahu do aplikační logiky. |
| **Logování & Health** | **Serilog + ASP.NET Core Health Checks** | Strukturované logování obohacené o `TraceId` a `UserId`; endpointy `/health/live` a `/health/ready` kontrolující spojení s PostgreSQL. |
| **Kvalita kódu** | **`Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`** | Central Package Management (CPM), `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` a statické analyzátory kódu od prvního commitu. |

---

## 2. Architektura řešení (Clean Architecture + Feature Slices)

Řešení je rozděleno do **4 zdrojových projektů** (`src/`) a **3 testovacích projektů** (`tests/`). Navenek platí striktní pravidlo závislostí **Clean Architecture**, uvnitř `Application` a `Api` je kód členěn podle **funkčních celků (Features)**.

```mermaid
flowchart TD
    Client["REST Klient (Frontend / Scalar / Mobil)"] --> Api["GarageLogiq.Api (Minimal APIs, Middleware, Auth Policies)"]
    Api --> App["GarageLogiq.Application (CQRS Use-Cases, Validátory, Abstrakce)"]
    Api -. "Composition Root (DI registrace)" .-> Infra["GarageLogiq.Infrastructure (EF Core 10, PostgreSQL, Storage, Email, JWT)"]
    Infra --> App
    App --> Domain["GarageLogiq.Domain (Agregáty, Entity, Value Objects, Domain Events, Result)"]
    Infra --> Domain
    Infra --> Db[("PostgreSQL :5432")]
    Infra --> Disk[("Lokální úložiště příloh (IFileStorage)")]
```

### Rozdělení odpovědností vrstev

1. **`GarageLogiq.Domain` (Nulové závislosti na NuGet balíčcích)**
   - **Obsah:** Aggregate Roots (`Vehicle`, `User`), entity (`FuelingRecord`, `MaintenanceRecord`, `MaintenanceItem`, `MaintenanceReminder`, `Attachment`, `RefreshToken`, jednorázové verifikační/reset tokeny), Value Objects (`Vin`, `LicensePlate`, `Odometer`, `Money`, `CostEntry`, `FuelQuantity`), doménové služby (např. kalkulátor spotřeby „plná–plná“ a kontrola časové osy tachometru), doménové události (`IDomainEvent`) a `Result<T>` / `Error`.
   - **Odůvodnění:** 100% čistá byznys logika nezávislá na databázi i webovém frameworku.

2. **`GarageLogiq.Application` (Závisí pouze na `Domain` + `FluentValidation`)**
   - **Obsah:** Use-cases ve složkách podle features (`Features/Auth`, `Features/Admin`, `Features/Vehicles`, `Features/Fuelings`, `Features/Maintenance`, `Features/Reminders`, `Features/Attachments`, `Features/Stats`).
   - **Vlastní lehký CQRS Dispatcher + Decorators (místo MediatRu):**
     - Vyhýbá se komerční licenci MediatRu (v13+), zachovává přímou navigaci přes *F12 (Go To Implementation)* a pomocí `ValidationDecorator` a `LoggingDecorator` transparentně řeší průřezové starosti v ~50 řádcích čistého C# kódu.
   - **Klíčové rozšiřitelné abstrakce:** `IVehicleAccessService` (odděluje kontrolu přístupu k vozidlu tak, aby šlo v budoucnu snadno doplnit sdílení vozidel v rodině/firmě bez přepisování handlerů), `IFileStorage`, `IEmailSender`, `ICurrentUser`, `IUnitOfWork`.

3. **`GarageLogiq.Infrastructure` (Závisí na `Application` a `Domain`)**
   - **Obsah:** `ApplicationDbContext`, `IEntityTypeConfiguration<T>`, migrace, `AuditableEntityInterceptor`, `DomainEventsInterceptor`, `LocalDiskFileStorage`, `DevelopmentLogEmailSender`, JWT a hashovací služby, `DevelopmentDataSeeder`.

4. **`GarageLogiq.Api` (Závisí na `Application` a skládá `Infrastructure`)**
   - **Obsah:** Minimal API endpoint skupiny (`/api/v1/...`), převod `Result<T>` na RFC 9457 `ProblemDetails`, `GlobalExceptionHandler`, Rate Limiting, OpenAPI + Scalar UI.

---

## 3. Odsouhlasená doménová pravidla a klíčové vzory

### Přehled návrhových vzorů
- **Result Pattern (`Result<T>` + `Error`):** Očekávané doménové chyby (nekonzistentní tachometr, nepovolené palivo vozu, neschválený e-mail, nenalezený záznam) se neřeší výjimkami, ale typovaným výsledkem překládaným do `ProblemDetails`.
- **Rich Domain Model & Factory Methods:** Privátní settery a konstruktory, změna stavu výhradně přes doménové metody kontrolující invarianty.
- **Value Objects:** `Vin`, `LicensePlate`, `Odometer`, `Money` + `CostEntry` (ochrana proti *Primitive Obsession*).
- **Domain Events (`IDomainEvent`):** Čisté oddělení vedlejších efektů v rámci domény/aplikace – např. *po zapsání servisu provázaného s opakovanou připomínkou se automaticky přepočte a naplánuje další termín*; *po smazání záznamu či vozidla se přes událost odstraní fyzické soubory příloh z úložiště*.
- **Strategy / Adapter Pattern (`IFileStorage`, `IEmailSender`, `IVehicleAccessService`):** Odstínění externích systémů a budoucích rozšíření za čistými rozhraními.
- **Decorator Pattern + Pragmatické CQRS:** Oddělení zápisových modelů (přes agregáty) od čtecích dotazů (`AsNoTracking` SQL projekce do DTO) obalených validační a logovací vrstvou.

### Detailní doménová pravidla (výstup z `/grill-me`)

1. **Vlastnictví vozidel a připravenost na sdílení:**
   - V první verzi má vozidlo jednoho vlastníka (`OwnerId`), ale ověřování oprávnění probíhá přes centralizovanou politiku/službu (`IVehicleAccessService`), takže budoucí přidání tabulky `vehicle_members` (role `Owner`, `Driver`, `Viewer`) si nevyžádá přepis aplikačních handlerů. Přístup k cizímu vozidlu vždy vrací `404 Not Found` (ochrana proti IDOR).
2. **Pohony a paliva (včetně duálních nádrží):**
   - Vozidlo eviduje `PrimaryFuelType` a volitelný `SecondaryFuelType` (pro kombinované pohony jako Benzín + LPG, Benzín + CNG nebo Plug-in Hybridy Benzín/Nafta + Elektřina).
   - Podporované jednotky: `Liters` (`l`), `Kilograms` (`kg`), `KilowattHours` (`kWh`). Při zápisu tankování/nabíjení doména ověří, že zadaný druh energie odpovídá primárnímu nebo sekundárnímu palivu daného vozidla.
3. **Výpočet reálné spotřeby metodou „plná–plná nádrž“:**
   - Každé tankování/nabíjení nese příznaky `IsFullTank` a `MissedPreviousFueling`.
   - Částečná dotankování (`IsFullTank = false`) se kumulují a přesná spotřeba za celý úsek (`l/100 km`, `kg/100 km`, `kWh/100 km`) se vypočte při nejbližším tankování do plné nádrže (`IsFullTank = true`), pro každé palivo vozu samostatně.
   - Příznak `MissedPreviousFueling = true` bezpečně přeruší výpočetní řadu, pokud uživatel zapomněl zapsat předchozí účtenku, aby nedošlo ke zkreslení průměrné spotřeby.
4. **Časová osa tachometru (`Odometer`) a zpětné zápisy:**
   - Uživatel může zadávat i starší (historické) záznamy z nalezených účtenek.
   - Doména hlídá **časovou konzistenci osy tachometru**: starší záznam nesmí mít vyšší stav km než časově novější záznam a žádný záznam nesmí klesnout pod počáteční stav tachometru vozu (`InitialOdometer`). `Vehicle.CurrentOdometer` vždy drží nejvyšší dosaženou hodnotu.
5. **Měny a zahraniční platby (`CostEntry` / `Money`):**
   - Každé vozidlo má definovanou hlavní měnu (`BaseCurrency`, např. `CZK`).
   - U servisu i tankování se ukládá původní částka a měna (`OriginalAmount`, `OriginalCurrency`) spolu s částkou v hlavní měně vozu (`BaseAmount`). Při platbě v hlavní měně vozu se `BaseAmount` nastaví automaticky 1:1; při platbě v cizině (např. `EUR`) uživatel zadá strženou částku v hlavní měně (nebo kurz), díky čemuž jsou celkové statistiky a TCO přesné bez závislosti na externím kurzovním API.
6. **Údržba, položky a opakující se připomínky:**
   - Záznam údržby (`MaintenanceRecord`) může mít volitelný rozpad na položky dílů a práce (`MaintenanceItem`). Jsou-li položky zadány, celková cena je určena jejich součtem; jinak uživatel zadá přímo celkovou cenu.
   - Připomínky (`MaintenanceReminder`) podporují **jednorázové** i **opakující se intervaly** (`IntervalKilometers` a/nebo `IntervalMonths`, např. výměna oleje každých `15 000 km` nebo `12 měsíců`). Zapsání provázaného servisu připomínku označí za splněnou a u opakovaného intervalu automaticky vytvoří/posune další termín. Stav připomínky (`Upcoming`, `DueSoon`, `Overdue`) se vyhodnocuje vůči aktuálnímu tachometru a datu.
7. **Přílohy (`Attachment` + `IFileStorage`):**
   - K záznamům údržby a tankování lze nahrávat přílohy (PDF faktury, fotky účtenek – validace povolených MIME typů a max. velikosti souboru). Soubory jsou uloženy mimo veřejný webroot a stahují se přes autorizovaný endpoint po ověření přístupu k vozidlu.
8. **Mazání dat vs. Archivace:**
   - Vozidla mají explicitní **Archivaci (`IsArchived`)** pro prodaná či vyřazená auta se zachováním celé historie.
   - Operace `DELETE` (u vozidla, servisu, tankování či přílohy) provádí skutečný **Hard Delete** v databázi a přes doménovou událost odstraní i související fyzické soubory příloh z úložiště (čistá DB a soulad s GDPR).
9. **Kompletní správa účtů a Role (`User`, `Admin`):**
   - Registrace s potvrzením e-mailu, přihlášení, rotace Refresh Tokenů, odhlášení (vč. ze všech zařízení), změna hesla a obnova zapomenutého hesla přes jednorázové hashované tokeny a `IEmailSender`.
   - Role `Admin` umožňuje základní správu uživatelů (přehled účtů, aktivace/deaktivace).

---

## 4. Databázový model (PostgreSQL `:5432`)

```mermaid
erDiagram
    USERS ||--o{ REFRESH_TOKENS : owns
    USERS ||--o{ USER_TOKENS : requests
    USERS ||--o{ VEHICLES : owns
    VEHICLES ||--o{ FUELING_RECORDS : has
    VEHICLES ||--o{ MAINTENANCE_RECORDS : has
    MAINTENANCE_RECORDS ||--o{ MAINTENANCE_ITEMS : contains
    VEHICLES ||--o{ MAINTENANCE_REMINDERS : schedules
    MAINTENANCE_RECORDS ||--o{ ATTACHMENTS : attaches
    FUELING_RECORDS ||--o{ ATTACHMENTS : attaches

    USERS {
        uuid id PK
        string email UK
        string password_hash
        string full_name
        string role
        boolean email_confirmed
        boolean is_active
        timestamptz created_at_utc
    }
    REFRESH_TOKENS {
        uuid id PK
        uuid user_id FK
        string token_hash UK
        timestamptz expires_at_utc
        timestamptz revoked_at_utc
    }
    USER_TOKENS {
        uuid id PK
        uuid user_id FK
        string purpose
        string token_hash UK
        timestamptz expires_at_utc
        timestamptz consumed_at_utc
    }
    VEHICLES {
        uuid id PK
        uuid owner_id FK
        string name
        string make
        string model
        int manufacture_year
        string license_plate
        string vin
        string primary_fuel_type
        string secondary_fuel_type
        string base_currency
        int initial_odometer_km
        int current_odometer_km
        boolean is_archived
        uint xmin
    }
    FUELING_RECORDS {
        uuid id PK
        uuid vehicle_id FK
        timestamptz fueled_at_utc
        int odometer_km
        string fuel_type
        string unit
        decimal quantity
        decimal original_amount
        string original_currency
        decimal base_amount
        boolean is_full_tank
        boolean missed_previous_fueling
        decimal consumption_per_100km
        string station_name
        string notes
    }
    MAINTENANCE_RECORDS {
        uuid id PK
        uuid vehicle_id FK
        uuid completed_reminder_id FK
        date performed_on
        int odometer_km
        string category
        string title
        decimal original_amount
        string original_currency
        decimal base_amount
        string workshop_name
        string notes
    }
    MAINTENANCE_ITEMS {
        uuid id PK
        uuid maintenance_record_id FK
        string name
        decimal original_amount
        string part_number
    }
    MAINTENANCE_REMINDERS {
        uuid id PK
        uuid vehicle_id FK
        string title
        string category
        int due_at_odometer_km
        date due_on_date
        int interval_km
        int interval_months
        boolean is_completed
    }
    ATTACHMENTS {
        uuid id PK
        uuid vehicle_id FK
        uuid maintenance_record_id FK
        uuid fueling_record_id FK
        string original_file_name
        string content_type
        long size_bytes
        string storage_key UK
        timestamptz uploaded_at_utc
    }
```

---

## 5. Přehled REST API endpointů (`/api/v1`)

| Skupina | Metoda & Cesta | Účel |
| :--- | :--- | :--- |
| **Auth & Účet** | `POST /api/v1/auth/register` | Registrace uživatele + odeslání potvrzovacího odkazu přes `IEmailSender` |
| | `POST /api/v1/auth/confirm-email` | Potvrzení e-mailové adresy jednorázovým tokenem |
| | `POST /api/v1/auth/login` | Přihlášení -> vrací `AccessToken` + `RefreshToken` |
| | `POST /api/v1/auth/refresh` | Rotace Refresh Tokenu |
| | `POST /api/v1/auth/logout` | Revokace aktuálního (nebo všech) Refresh Tokenů |
| | `POST /api/v1/auth/forgot-password` | Vystavení tokenu pro obnovu hesla přes `IEmailSender` |
| | `POST /api/v1/auth/reset-password` | Nastavení nového hesla pomocí reset tokenu |
| | `GET / PUT /api/v1/users/me` | Detail a úprava profilu přihlášeného uživatele |
| | `POST /api/v1/users/me/change-password` | Změna hesla přihlášeného uživatele |
| **Admin** | `GET /api/v1/admin/users` | Stránkovaný přehled uživatelů (pouze role `Admin`) |
| | `PATCH /api/v1/admin/users/{userId}/status` | Aktivace / deaktivace uživatelského účtu (`Admin`) |
| **Vozidla** | `GET / POST /api/v1/vehicles` | Seznam vozidel (filtr aktivní/archivovaná) a založení nového vozidla |
| | `GET / PUT / DELETE /api/v1/vehicles/{vehicleId}` | Detail, úprava a trvalé smazání vozidla (vč. úklidu příloh) |
| | `PATCH /api/v1/vehicles/{vehicleId}/odometer` | Samostatná aktualizace stavu tachometru |
| | `POST /api/v1/vehicles/{vehicleId}/archive` | Archivace / obnovení vozidla |
| **Tankování** | `GET / POST /api/v1/vehicles/{vehicleId}/fuelings` | Historie tankování/nabíjení a zápis nového tankování (přepočet spotřeby „plná–plná“) |
| | `GET / PUT / DELETE /api/v1/vehicles/{vehicleId}/fuelings/{fuelingId}` | Detail, úprava a smazání záznamu tankování |
| **Údržba** | `GET / POST /api/v1/vehicles/{vehicleId}/maintenance` | Stránkovaná a filtrovaná historie údržby a zápis servisu (vč. položek a navázání na připomínku) |
| | `GET / PUT / DELETE /api/v1/vehicles/{vehicleId}/maintenance/{recordId}` | Detail, úprava a smazání záznamu údržby |
| **Připomínky** | `GET / POST /api/v1/vehicles/{vehicleId}/reminders` | Přehled servisních intervalů (`Upcoming`, `DueSoon`, `Overdue`) a založení intervalu |
| | `PUT / DELETE /api/v1/vehicles/{vehicleId}/reminders/{reminderId}` | Úprava a smazání připomínky |
| | `POST /api/v1/vehicles/{vehicleId}/reminders/{reminderId}/complete` | Ruční splnění připomínky (s případným vygenerováním dalšího intervalu) |
| **Přílohy** | `POST /api/v1/vehicles/{vehicleId}/maintenance/{recordId}/attachments` | Nahrání PDF faktury / fotky účtenky k záznamu údržby (`multipart/form-data`) |
| | `POST /api/v1/vehicles/{vehicleId}/fuelings/{fuelingId}/attachments` | Nahrání fotky účtenky k záznamu tankování (`multipart/form-data`) |
| | `GET / DELETE /api/v1/vehicles/{vehicleId}/attachments/{attachmentId}` | Autorizované stažení souboru a smazání přílohy |
| **Statistiky** | `GET /api/v1/vehicles/{vehicleId}/stats` | Celkové náklady v hlavní měně vozu (palivo vs. servis, po rocích/kategoriích), spotřeba dle paliva a TCO na 1 km |

---

## 6. Strategie testování a lokální vývoj

- **Lokální vývoj (`Development`):** Při startu API se (pokud je v konfiguraci povoleno) automaticky aplikují EF Core migrace na `localhost:5432` (např. databáze `garagelogiq_dev`) a `DevelopmentDataSeeder` vytvoří výchozího `Admin` uživatele i demo účet s ukázkovými vozidly, historií tankování, servisů a připomínek.
- **Architektonické testy (`NetArchTest.Rules`):** Ověřují čistotu vrstev, zapouzdření domény a konvence handlerů.
- **Unit testy (`xUnit` + `Shouldly` + `NSubstitute`):** Testují Value Objects, časovou osu tachometru, kalkulaci spotřeby „plná–plná“, cizí měny, opakující se připomínky a validátory.
- **Integrační API testy (`WebApplicationFactory<Program>` + PostgreSQL `:5432` + `Respawn`):** End-to-end HTTP testy proti samostatné testovací databázi `garagelogiq_test` s milisekundovým čištěním stavu mezi testy.

---

## 7. Postup vývoje (9 iterativních fází)

1. **Fáze 1 – Kostra řešení, standardy kvality a jádro domény:** `global.json` (`.NET 10`), `.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, projekty v `src/` a `tests/`, základní stavební bloky domény (`Entity`, `AggregateRoot`, `Result`, `Error`, `IDomainEvent`) + architektonické testy.
2. **Fáze 2 – Infrastruktura, CQRS pipeline a PostgreSQL napojení:** Vlastní CQRS rozhraní + `ValidationDecorator` a `LoggingDecorator`, `ApplicationDbContext` (`:5432`, `snake_case`, audit a domain-event interceptory), RFC 9457 `ProblemDetails`, Serilog, Health Checks, OpenAPI + Scalar UI.
3. **Fáze 3 – Kompletní Auth, správa účtů a Role (`User` / `Admin`):** Registrace + potvrzení e-mailu přes `IEmailSender` (výpis do logu v devu), JWT + rotace Refresh Tokenů, reset a změna hesla, správa profilu, admin endpointy pro správu uživatelů, Rate Limiting + testy.
4. **Fáze 4 – Správa vozidel (`Vehicle` Aggregate):** Value Objects (`Vin`, `LicensePlate`, `Odometer`), podpora primárního a sekundárního paliva i hlavní měny vozu, `IVehicleAccessService`, CRUD + archivace a hard-delete + testy.
5. **Fáze 5 – Evidence tankování a nabíjení (`FuelingRecord`):** Zpětné zápisy s kontrolou časové osy tachometru, platby v cizí měně, přesný přepočet spotřeby metodou „plná–plná“ + `MissedPreviousFueling`, stránkované přehledy + testy.
6. **Fáze 6 – Záznamy o údržbě a položky (`MaintenanceRecord` & `MaintenanceItem`):** Zápis servisních úkonů s volitelným rozpadem na díly/práci, podpora cizích měn, filtrování a stránkování historie + testy.
7. **Fáze 7 – Servisní připomínky (`MaintenanceReminder`) a Statistiky provozu (`/stats`):** Jednorázové i opakující se intervaly (automatický posun po zapsání servisu přes doménovou logiku/událost) a analytický endpoint TCO a spotřeby + testy.
8. **Fáze 8 – Správa příloh (`Attachment` & `IFileStorage`):** Bezpečný upload a stahování PDF faktur a fotek účtenek u servisů i tankování, validace souborů a automatické mazání fyzických souborů při `DELETE` + testy.
9. **Fáze 9 – Finální vyleštění ukázkového projektu:** `DevelopmentDataSeeder` (Admin + bohatý demo účet), auto-migrace v `Development`, kompletní OpenAPI popisky a příklady, `.http` kolekce pro testování všech scénářů a reprezentativní `README.md` (vč. ADR).
