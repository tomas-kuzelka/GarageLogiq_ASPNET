# GarageLogiq – Architektonické, komponentové a nasazovací diagramy

Tento dokument zachycuje statickou a provozní architekturu systému **GarageLogiq** na několika úrovních detailu (od kontextového pohledu přes vnitřní komponenty vrstev Clean Architecture až po kontejnerové nasazení a testovací pyramidu).

---

## 1. Kontextový diagram systému (C4 – Level 1)

Zobrazuje postavení backendu **GarageLogiq REST API** vůči uživatelům, klientským aplikacím a okolním infrastrukturním systémům.

```mermaid
flowchart TB
    Guest(["Nepřihlášený uživatel (Host)"])
    Owner(["Přihlášený vlastník vozidla (User)"])
    Admin(["Systémový administrátor (Admin)"])

    subgraph Clients["Klientské aplikace"]
        Scalar["Scalar UI / HTTP klient (.http)"]
        WebOrMobile["Budoucí Web SPA / Mobilní aplikace"]
    end

    Guest --> Clients
    Owner --> Clients
    Admin --> Clients

    Clients -- "HTTPS / JSON + multipart/form-data (JWT Bearer)" --> ApiSystem["GarageLogiq REST API (.NET 10 LTS)"]

    ApiSystem -- "SQL / TCP :5432 (EF Core 10 + Npgsql)" --> Postgres[("PostgreSQL 17 Databáze")]
    ApiSystem -- "IFileStorage (mimo webroot)" --> FileStore[("Úložiště příloh (Lokální disk / S3 / Blob)")]
    ApiSystem -- "IEmailSender (verifikace a obnova hesla)" --> EmailOut["E-mailový adaptér (Dev Log / SMTP)"]
```

---

## 2. Clean Architecture a vnitřní komponenty vrstev (C4 – Level 2 & 3)

Znázorňuje rozdělení do 4 produkčních projektů v `src/` a směr závislostí (všechny šipky směřují dovnitř směrem k čisté doméně `GarageLogiq.Domain`).

```mermaid
flowchart TB
    subgraph ApiLayer["GarageLogiq.Api (Presentation & Composition Root)"]
        Endpoints["IEndpointGroup moduly (/api/v1/auth, users, admin, vehicles, fuelings, maintenance, reminders, attachments, stats)"]
        ApiInfra["ApiResults (RFC 9457 ProblemDetails) + GlobalExceptionHandler"]
        Security["JWT Bearer + AuthorizationPolicies + RateLimiter"]
        OpenApiScalar["Microsoft.AspNetCore.OpenApi + BearerTransformer + Scalar UI"]
    end

    subgraph AppLayer["GarageLogiq.Application (Use-Cases & CQRS Pipeline)"]
        LogDec["LoggingDecorator (měření času + strukturovaný log)"]
        ValDec["ValidationDecorator (FluentValidation -> ValidationError)"]
        Handlers["CommandHandlers & QueryHandlers (Feature Slices)"]
        EventHandlers["IDomainEventHandler (úklid příloh po smazání entit)"]
        Ports["Abstrakce (IVehicleAccessService, IFileStorage, IEmailSender, IUnitOfWork, Repozitáře)"]
    end

    subgraph InfraLayer["GarageLogiq.Infrastructure (I/O & Persistence Adapters)"]
        DbCtx["ApplicationDbContext (snake_case + ComplexProperty + xmin)"]
        Interceptors["AuditableEntityInterceptor + DomainEventsInterceptor"]
        Repos["EF Core Repozitáře + OdometerTimelineService + VehicleStatsQueryService"]
        Crypto["PasswordHasher (PBKDF2-SHA512) + TokenProvider (JWT + SHA-256)"]
        StorageEmail["LocalDiskFileStorage + DevelopmentLogEmailSender + DatabaseInitializer"]
    end

    subgraph DomainLayer["GarageLogiq.Domain (Pure Domain Core - 0 NuGet závislostí)"]
        Aggregates["Aggregate Roots (User, Vehicle)"]
        Entities["Entity (RefreshToken, UserActionToken, FuelingRecord, MaintenanceRecord, MaintenanceItem, MaintenanceReminder, Attachment)"]
        ValueObjects["Value Objects (Email, CurrencyCode, CostEntry, Odometer, Vin, LicensePlate)"]
        DomainServices["Doménové služby (FuelConsumptionCalculator, OdometerTimelineValidator, FileSignatureValidator)"]
        Primitives["Stavební bloky (AggregateRoot, Entity, Result, Error, IDomainEvent)"]
    end

    Endpoints --> Security
    Endpoints --> LogDec
    LogDec --> ValDec
    ValDec --> Handlers
    Handlers --> Ports
    Handlers --> Aggregates
    Handlers --> DomainServices
    EventHandlers --> Ports
    Endpoints --> ApiInfra

    InfraLayer -- "implementuje rozhraní" --> Ports
    DbCtx --> Interceptors
    Repos --> DbCtx
    InfraLayer --> DomainLayer
    AppLayer --> DomainLayer
```

---

## 3. Nasazovací a kontejnerová topologie (`compose.yaml` vs. lokální vývoj)

```mermaid
flowchart LR
    subgraph HostMachine["Hostitelské prostředí / Server"]
        Browser["Prohlížeč / Klient (:5180)"]

        subgraph DockerNetwork["Privátní síť kontejnerů (compose.yaml)"]
            ApiContainer["Kontejner garagelogiq-api (.NET 10 non-root :8080)"]
            PgContainer[("Kontejner garagelogiq-postgres (PostgreSQL 17 :5432)")]
            VolAttachments[("Volume: garagelogiq_attachments (/app/storage/attachments)")]
            VolPgData[("Volume: garagelogiq_pgdata (/var/lib/postgresql/data)")]
        end
    end

    Browser -- "HTTP :5180 -> :8080" --> ApiContainer
    ApiContainer -- "Healthcheck /health/ready + Npgsql" --> PgContainer
    ApiContainer -- "Čtení a zápis PDF / obrázků" --> VolAttachments
    PgContainer -- "Perzistence tabulek a indexů" --> VolPgData
```

---

## 4. Testovací architektura (3 úrovně automatizované kontroly kvality)

```mermaid
flowchart BT
    ArchTests["GarageLogiq.ArchitectureTests (NetArchTest.Rules - závislosti vrstev, sealed handlery, privátní konstruktory entit)"]
    UnitTests["GarageLogiq.UnitTests (xUnit + Shouldly - Value Objects, plná-plná spotřeba, časová osa km, magic-bytes, PBKDF2, CQRS pipeline)"]
    IntTests["GarageLogiq.IntegrationTests (WebApplicationFactory + reálná PostgreSQL garagelogiq_test + Respawn + izolované diskové úložiště)"]

    ArchTests --> QualityGate["Kompilace s TreatWarningsAsErrors + XML Dokumentace (CS1591)"]
    UnitTests --> ArchTests
    IntTests --> UnitTests
```
