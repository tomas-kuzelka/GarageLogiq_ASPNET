# GarageLogiq – REST API pro evidenci vozidel, tankování a údržby

**GarageLogiq** je ukázkový backendový projekt postavený na **.NET 10 LTS (ASP.NET Core Minimal APIs)** a **PostgreSQL**, navržený s maximálním důrazem na čistotu kódu, **Clean Architecture**, **Tactical Domain-Driven Design (DDD)**, moderní návrhové vzory a víceúrovňové automatizované testování.

Podrobná projektová dokumentace a Mermaid diagramy ([rozcestník `./docs/README.md`](./docs/README.md)):
- [Architektonický návrh a postup vývoje](./docs/architecture_and_roadmap.md)
- [Systémová architektura, C4 kontext, nasazení a testovací pyramida](./docs/system_architecture_diagram.md)
- [Use Case diagram a katalog případů užití](./docs/use_case_diagram.md)
- [Databázový ER diagram (PostgreSQL schéma)](./docs/database_er_diagram.md)
- [Třídní diagramy domény, Result Patternu a CQRS pipeline](./docs/class_diagrams.md)
- [Stavové diagramy entit (User, RefreshToken, Vehicle, Reminder)](./docs/state_diagrams.md)
- [Sekvenční diagramy klíčových aplikačních toků](./docs/sequence_diagrams.md)
- [Vývojové diagramy doménových algoritmů a HTTP pipeline](./docs/algorithm_flowcharts.md)
- [Git workflow, historie fází a CI/CD Quality Gate](./docs/git_workflow_diagram.md)

---

## Hlavní funkční a doménové pilíře

- **Autentizace, správa účtu a role (`User`, `Admin`):** Registrace s potvrzením e-mailu přes `IEmailSender`, přihlášení s krátkodobým JWT Access Tokenem a rotačním Refresh Tokenem (včetně **detekce zneužití již rotovaného tokenu** – *Reuse Detection*), obnova zapomenutého hesla, `PBKDF2-HMAC-SHA512` (210 000 iterací) a Rate Limiting.
- **Správa vozidel a kombinovaných pohonů:** Podpora spalovacích i elektrických pohonů včetně **sekundárního paliva** (LPG, CNG bi-fuel, Plug-in Hybridy – `l`, `kg`, `kWh`), validace **VIN dle normy ISO 3779**, hlavní účetní měna vozu (`BaseCurrency`), archivace prodaných vozidel i trvalé smazání (GDPR).
- **Evidence tankování / nabíjení a výpočet spotřeby „plná–plná“:** Přesný doménový algoritmus kumulující částečná dotankování do nejbližší plné nádrže (`IsFullTank`), podpora vynechaného záznamu (`MissedPreviousFueling`) a oddělené řady spotřeby pro každé palivo u duálních vozů.
- **Křížová časová osa stavu tachometru (`OdometerTimelineValidator`):** Umožňuje zpětné dopisování nalezených účtenek při striktním hlídání chronologické neklesající posloupnosti kilometrů napříč tankováním i servisy.
- **Víceměnové náklady (`CostEntry`):** Platby v hlavní měně vozu se přenášejí automaticky 1:1; platby na dovolené v cizí měně (např. `EUR`) uchovávají původní částku i strženou částku v hlavní měně vozu pro přesné výpočty TCO bez závislosti na externích kurzovních API.
- **Údržba, položky a opakující se připomínky:** Servisní záznamy podporují jednorázovou částku i položkový rozpad na díly a práci (`MaintenanceItem`). Provázání servisu s připomínkou (`CompletedReminderId`) v jedné transakci splní stávající připomínku a u opakovaného intervalu (např. *15 000 km / 12 měsíců*) automaticky naplánuje další cyklus.
- **Bezpečné přílohy (`Attachment` + `IFileStorage`):** Nahrávání PDF faktur a fotek účtenek s kontrolou binárních **magic-bytes** hlaviček, ukládáním mimo `wwwroot`, ochranou proti path-traversalu a automatickým fyzickým úklidem souborů přes doménové události při smazání přílohy, záznamu nebo celého vozidla.
- **Analytika provozních nákladů (`/stats`):** Celkové náklady (TCO), náklady na 1 km, spotřeba podle druhu paliva, procentuální podíl kategorií servisu, meziroční srovnání a souhrn urgence připomínek (`Overdue`, `DueSoon`, `Upcoming`).

---

## Architektura a struktura řešení

```mermaid
flowchart TD
    Client["REST Klient / Scalar UI"] --> Api["GarageLogiq.Api (Minimal APIs, JWT, ProblemDetails, RateLimiting)"]
    Api --> App["GarageLogiq.Application (CQRS, Decorators, FluentValidation, Abstrakce)"]
    Api -. "Composition Root" .-> Infra["GarageLogiq.Infrastructure (EF Core 10, Npgsql, Storage, Crypto)"]
    Infra --> App
    App --> Domain["GarageLogiq.Domain (Agregáty, Entity, Value Objects, Domain Events, Result)"]
    Infra --> Domain
    Infra --> Db[("PostgreSQL :5432")]
    Infra --> Disk[("IFileStorage (Lokální disk / Cloud Blob)")]
```

| Projekt | Odpovědnost |
| :--- | :--- |
| `src/GarageLogiq.Domain` | Čistý doménový model s **nulovými externími NuGet závislostmi** (`AggregateRoot`, `Entity`, Value Objects, `Result<T>`, `Error`, doménové služby a události). |
| `src/GarageLogiq.Application` | Use-cases členěné podle funkčních celků (*Feature Slices*), vlastní lehká CQRS pipeline s `ValidationDecorator` a `LoggingDecorator`, handlery doménových událostí. |
| `src/GarageLogiq.Infrastructure` | `ApplicationDbContext` (EF Core 10 + `Npgsql` + `snake_case`), migrace, `AuditableEntityInterceptor`, `DomainEventsInterceptor`, `LocalDiskFileStorage`, JWT a PBKDF2 kryptografie, `DatabaseInitializer`. |
| `src/GarageLogiq.Api` | Verzované Minimal API endpointy (`/api/v1`), překlad `Result` na RFC 9457 `ProblemDetails`, `GlobalExceptionHandler`, Serilog, Health Checks a Scalar UI. |
| `tests/GarageLogiq.ArchitectureTests` | Automatická kontrola závislostí vrstev, zapouzdření domény a jmenných konvencí pomocí `NetArchTest.Rules`. |
| `tests/GarageLogiq.UnitTests` | Rychlé doménové, aplikační a kryptografické unit testy (`xUnit` + `Shouldly` + `NSubstitute`). |
| `tests/GarageLogiq.IntegrationTests` | End-to-end HTTP testy přes `WebApplicationFactory<Program>` proti reálné PostgreSQL databázi `garagelogiq_test` s čištěním pomocí `Respawn`. |

---

## Rychlé spuštění (Lokální vývoj)

### Požadavky
- **.NET 10 SDK** (`10.0.404` nebo novější `10.0.x`, připnuto v `global.json`)
- **PostgreSQL** běžící na `localhost:5432` (nebo Docker pro `docker compose up`)

### 1. Nastavení tajemství mimo Git (`dotnet user-secrets`)
```powershell
dotnet user-secrets set "ConnectionStrings:Database" "Host=localhost;Port=5432;Database=garagelogiq_dev;Username=postgres;Password=YOUR_PASSWORD" --project src/GarageLogiq.Api/GarageLogiq.Api.csproj
dotnet user-secrets set "Auth:JwtSigningKey" "replace-with-random-secret-key-at-least-32-characters-long!" --project src/GarageLogiq.Api/GarageLogiq.Api.csproj
```

### 2. Spuštění API
```powershell
dotnet run --project src/GarageLogiq.Api/GarageLogiq.Api.csproj
```
V prostředí `Development` aplikace při startu automaticky vytvoří databázi `garagelogiq_dev`, aplikuje všechny EF Core migrace a naseeduje ukázková data:

| Role | E-mail | Heslo | Obsah účtu |
| :--- | :--- | :--- | :--- |
| **User (Demo)** | `demo@garagelogiq.cz` | `DemoPass123!` | Škoda Octavia IV TDI + Škoda Superb iV PHEV, historie tankování (vč. `EUR`), položkové servisy a připomínky |
| **Admin** | `admin@garagelogiq.cz` | `AdminPass123!` | Přístup ke správě uživatelů (`/api/v1/admin/users`) |

- **Interaktivní dokumentace Scalar UI:** `http://localhost:5180/scalar/v1`
- **OpenAPI JSON schéma:** `http://localhost:5180/openapi/v1.json`
- **Health Checks:** `http://localhost:5180/health/live` a `http://localhost:5180/health/ready`
- **Připravené HTTP scénáře:** [`src/GarageLogiq.Api/GarageLogiq.Api.http`](./src/GarageLogiq.Api/GarageLogiq.Api.http)

*(Alternativní spuštění v kontejnerech: `docker compose up --build` vystaví API rovněž na `http://localhost:5180/scalar/v1`.)*

---

## Spuštění testů

```powershell
dotnet test GarageLogiq.slnx
```
> Integrační testy si na `localhost:5432` automaticky založí izolovanou databázi `garagelogiq_test`, aplikují migrace a mezi jednotlivými testy čistí tabulky v řádu milisekund pomocí knihovny `Respawn`.

---

## Klíčová architektonická rozhodnutí (ADR)

- **ADR-01 – Vlastní CQRS pipeline s dekorátory místo MediatRu:** Po přechodu MediatRu (v13+) na komerční licenci využíváme vlastní čistá rozhraní `ICommandHandler` / `IQueryHandler` obalená přes `ValidationDecorator` a `LoggingDecorator`. Endpointy mají explicitní závislosti a *Go To Implementation (F12)* v IDE vede přímo do handleru.
- **ADR-02 – Result Pattern + RFC 9457 `ProblemDetails`:** Očekávané doménové a validační chyby nevyhazují výjimky, ale vracejí typovaný `Result<T>`, který API vrstva deterministicky převádí na standardizovaný JSON `ProblemDetails` s `traceId`.
- **ADR-03 – Primární klíče `UUIDv7` (`Guid.CreateVersion7()`):** Kombinují sekvenční řazení v PostgreSQL B-Tree indexech (bez fragmentace stránek typické pro `UUIDv4`) s nemožností odhadovat počet či pořadí cizích záznamů v URL.
- **ADR-04 – Izolace přístupu přes `IVehicleAccessService` a anti-IDOR `404`:** Oprávnění k vozidlu (`Read`, `Write`, `Manage`) jsou soustředěna na jednom místě, což připravuje aplikaci na budoucí rodinné či firemní sdílení vozidel bez zásahu do use-casů. Přístup k cizímu ID vždy vrací `404 Not Found`.
- **ADR-05 – PostgreSQL konvence `snake_case`, `ComplexProperty` a `xmin`:** Tabulky a sloupce dodržují nativní konvence PostgreSQL, víceměnový `CostEntry` využívá EF Core 10 `ComplexProperty` a optimistické zamykání využívá systémový sloupec `xmin` (`IsRowVersion()`).
- **ADR-06 – Zpracování doménových událostí po commitu (`DomainEventsInterceptor`):** Doménové události se sbírají v `SavingChangesAsync` (včetně mazaných agregátů před jejich odpojením) a publikují až v `SavedChangesAsync`, takže vedlejší efekty na disku (`IFileStorage`) proběhnou výhradně po úspěšném uložení DB transakce.
- **ADR-07 – Kompilátorem vynucená kvalita a dokumentace:** `TreatWarningsAsErrors`, `Nullable`, `AnalysisLevel=latest-recommended` a `GenerateDocumentationFile=true` jsou aktivní napříč všemi produkčními projekty.
