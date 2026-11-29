# Třídní diagramy (UML Class Diagrams) – GarageLogiq

Tento dokument zachycuje statickou objektovou strukturu backendu **GarageLogiq** ve třech úrovních detailu:
1. **Doménová primitiva, Value Objects a Result Pattern** (`GarageLogiq.Domain.Abstractions` & `Common`)
2. **Doménový model agregátů, entit a doménových služeb** (`GarageLogiq.Domain`)
3. **CQRS Pipeline, dekorátory a infrastrukturní adaptéry** (`GarageLogiq.Application` & `GarageLogiq.Infrastructure`)

---

## 1. Doménová primitiva, Result Pattern a sdílené Value Objects

Základní stavební bloky doménové vrstvy zajišťují silné typování identifikátorů, evidenci doménových událostí na entitách, auditní časová razítka a explicitní návratové typy `Result<TValue>` namísto řízení toku výjimkami.

```mermaid
classDiagram
    direction TB

    class IDomainEvent {
        <<interface>>
        +Guid EventId
        +DateTimeOffset OccurredOnUtc
    }

    class DomainEventBase {
        <<abstract>>
        +Guid EventId
        +DateTimeOffset OccurredOnUtc
    }

    class IHasDomainEvents {
        <<interface>>
        +IReadOnlyCollection~IDomainEvent~ DomainEvents
        +ClearDomainEvents() void
    }

    class IAuditableEntity {
        <<interface>>
        +DateTimeOffset CreatedAtUtc
        +DateTimeOffset? UpdatedAtUtc
    }

    class Entity~TId~ {
        <<abstract>>
        +TId Id
        +IReadOnlyCollection~IDomainEvent~ DomainEvents
        #RaiseDomainEvent(IDomainEvent domainEvent) void
        +ClearDomainEvents() void
        +Equals(Entity~TId~? other) bool
    }

    class AggregateRoot~TId~ {
        <<abstract>>
        +DateTimeOffset CreatedAtUtc
        +DateTimeOffset? UpdatedAtUtc
    }

    class ErrorType {
        <<enumeration>>
        Failure
        Validation
        Problem
        NotFound
        Conflict
        Unauthorized
        Forbidden
    }

    class Error {
        <<record>>
        +string Code
        +string Description
        +ErrorType Type
        +Failure(string code, string description)$ Error
        +Validation(string code, string description)$ Error
        +NotFound(string code, string description)$ Error
        +Conflict(string code, string description)$ Error
        +Unauthorized(string code, string description)$ Error
        +Forbidden(string code, string description)$ Error
    }

    class ValidationError {
        <<record>>
        +IReadOnlyList~Error~ Errors
        +FromResults(IEnumerable~Result~ results)$ ValidationError
    }

    class Result {
        +bool IsSuccess
        +bool IsFailure
        +Error Error
        +Success()$ Result
        +Failure(Error error)$ Result
    }

    class Result~TValue~ {
        +TValue Value
        +Create(TValue? value)$ Result~TValue~
    }

    class CurrencyCode {
        <<ValueObject>>
        +string Value
        +Create(string? code)$ Result~CurrencyCode~
    }

    class CostEntry {
        <<ValueObject>>
        +decimal OriginalAmount
        +CurrencyCode OriginalCurrency
        +decimal BaseAmount
        +Create(decimal originalAmount, CurrencyCode originalCurrency, decimal? baseAmount, CurrencyCode vehicleCurrency)$ Result~CostEntry~
    }

    IDomainEvent <|.. DomainEventBase
    IHasDomainEvents <|.. Entity~TId~
    Entity~TId~ <|-- AggregateRoot~TId~
    IAuditableEntity <|.. AggregateRoot~TId~
    Entity~TId~ o-- "*" IDomainEvent : uchovává události

    Error <|-- ValidationError
    Error --> ErrorType : kategorizuje chybu
    Result --> Error : obsahuje při selhání
    Result <|-- Result~TValue~
    CostEntry *-- "1" CurrencyCode : OriginalCurrency
```

---

## 2. Doménový model agregátů, entit a doménových služeb

Hlavní doménový model zapouzdřuje veškerá business pravidla: správu uživatelů a bezpečnostních tokenů, vozový park s validací VIN/SPZ a stavu tachometru, výpočet spotřeby metodou **plná–plná**, položkový rozpis servisu, opakující se upomínky a binární validaci příloh.

```mermaid
classDiagram
    direction TB

    class User {
        <<AggregateRoot>>
        +Guid Id
        +Email Email
        +string PasswordHash
        +string DisplayName
        +UserRole Role
        +CurrencyCode PreferredCurrency
        +bool EmailConfirmed
        +bool IsActive
        +DateTimeOffset? LastLoginAtUtc
        +Register(Email email, string passwordHash, string displayName, CurrencyCode currency, UserRole role)$ Result~User~
        +ConfirmEmail() Result
        +UpdateProfile(string displayName, CurrencyCode preferredCurrency) Result
        +IssueRefreshToken(string tokenHash, DateTimeOffset expiresAtUtc, DateTimeOffset nowUtc) RefreshToken
        +IssueActionToken(UserTokenPurpose purpose, string tokenHash, DateTimeOffset expiresAtUtc, DateTimeOffset nowUtc) UserActionToken
        +RevokeAllRefreshTokens(DateTimeOffset revokedAtUtc) void
        +SetActiveStatus(bool isActive, DateTimeOffset nowUtc) void
    }

    class Email {
        <<ValueObject>>
        +string Value
        +Create(string? input)$ Result~Email~
    }

    class RefreshToken {
        <<Entity>>
        +Guid Id
        +Guid UserId
        +string TokenHash
        +DateTimeOffset ExpiresAtUtc
        +DateTimeOffset? RevokedAtUtc
        +Guid? ReplacedByTokenId
        +IsActive(DateTimeOffset nowUtc) bool
        +Revoke(DateTimeOffset revokedAtUtc, Guid? replacedByTokenId) void
    }

    class UserActionToken {
        <<Entity>>
        +Guid Id
        +Guid UserId
        +UserTokenPurpose Purpose
        +string TokenHash
        +DateTimeOffset ExpiresAtUtc
        +DateTimeOffset? UsedAtUtc
        +MarkAsUsed(DateTimeOffset usedAtUtc) Result
    }

    class Vehicle {
        <<AggregateRoot>>
        +Guid Id
        +Guid OwnerId
        +string Name
        +string Make
        +string Model
        +int Year
        +FuelType PrimaryFuelType
        +FuelType? SecondaryFuelType
        +Vin? Vin
        +LicensePlate? LicensePlate
        +Odometer InitialOdometer
        +Odometer CurrentOdometer
        +CurrencyCode BaseCurrency
        +bool IsArchived
        +Create(Guid ownerId, string name, string make, string model, int year, FuelType primaryFuel, Odometer initialOdometer, CurrencyCode baseCurrency)$ Result~Vehicle~
        +EnsureNotArchived() Result
        +SupportsFuelType(FuelType fuelType) bool
        +SyncCurrentOdometer(Odometer highestKnown) void
        +Archive() void
        +Restore() void
        +MarkAsDeleted() void
    }

    class Vin {
        <<ValueObject>>
        +string Value
        +Create(string? input)$ Result~Vin~
    }

    class LicensePlate {
        <<ValueObject>>
        +string NormalizedValue
        +string DisplayValue
        +Create(string? input)$ Result~LicensePlate~
    }

    class Odometer {
        <<ValueObject>>
        +int Kilometers
        +Create(int kilometers)$ Result~Odometer~
    }

    class FuelingRecord {
        <<Entity>>
        +Guid Id
        +Guid VehicleId
        +DateTimeOffset OccurredAtUtc
        +Odometer Odometer
        +FuelType FuelType
        +FuelUnit Unit
        +decimal Quantity
        +decimal PricePerUnit
        +CostEntry TotalCost
        +bool IsFullTank
        +bool MissedPreviousFueling
        +decimal? CalculatedConsumptionPer100Km
        +string? StationName
        +ApplyCalculatedConsumption(decimal? value) void
        +MarkAsDeleted() void
    }

    class FuelConsumptionCalculator {
        <<DomainService>>
        +RecalculateAll(IReadOnlyList~FuelingRecord~ chronologicalRecords)$ void
    }

    class OdometerTimelineValidator {
        <<DomainService>>
        +Validate(Odometer candidate, Odometer initialOdometer, OdometerTimelineBounds bounds)$ Result
    }

    class MaintenanceRecord {
        <<Entity>>
        +Guid Id
        +Guid VehicleId
        +DateOnly PerformedOn
        +Odometer Odometer
        +MaintenanceCategory Category
        +string Title
        +CostEntry TotalCost
        +string? WorkshopName
        +IReadOnlyCollection~MaintenanceItem~ Items
        +ReplaceItems(IReadOnlyList~MaintenanceItemDraft~ drafts, CurrencyCode vehicleCurrency) Result
        +MarkAsDeleted() void
    }

    class MaintenanceItem {
        <<Entity>>
        +Guid Id
        +Guid MaintenanceRecordId
        +string Name
        +string? PartNumber
        +decimal Quantity
        +decimal UnitPrice
        +decimal LineTotal
        +bool IsLabor
    }

    class MaintenanceReminder {
        <<Entity>>
        +Guid Id
        +Guid VehicleId
        +MaintenanceCategory Category
        +string Title
        +DateOnly? DueDate
        +Odometer? DueOdometer
        +bool IsRecurring
        +int? IntervalMonths
        +int? IntervalKilometers
        +DateTimeOffset? CompletedAtUtc
        +Guid? CompletedByMaintenanceRecordId
        +EvaluateStatus(DateOnly today, Odometer currentOdometer, int warningDays, int warningKm) ReminderStatus
        +Complete(DateTimeOffset completedAtUtc, DateOnly completedOnDate, Odometer completedAtOdometer, Guid? maintenanceRecordId) Result~MaintenanceReminder?~
    }

    class Attachment {
        <<Entity>>
        +Guid Id
        +Guid VehicleId
        +Guid? MaintenanceRecordId
        +Guid? FuelingRecordId
        +string OriginalFileName
        +string ContentType
        +long SizeBytes
        +string StorageKey
        +DateTimeOffset UploadedAtUtc
        +MarkAsDeleted() void
    }

    class FileSignatureValidator {
        <<DomainService>>
        +MaxFileSizeBytes$ long
        +ValidateHeader(string fileName, ReadOnlySpan~byte~ headerBytes, long sizeBytes)$ Result~VerifiedAttachmentFormat~
    }

    User *-- "1" Email
    User *-- "*" RefreshToken : spravuje relace
    User *-- "*" UserActionToken : spravuje jednorázové tokeny
    User "1" --> "*" Vehicle : vlastní (OwnerId)

    Vehicle *-- "0..1" Vin
    Vehicle *-- "0..1" LicensePlate
    Vehicle *-- "2" Odometer : Initial / Current
    Vehicle "1" --> "*" FuelingRecord : má tankování
    Vehicle "1" --> "*" MaintenanceRecord : má servisní záznamy
    Vehicle "1" --> "*" MaintenanceReminder : má upomínky
    Vehicle "1" --> "*" Attachment : má přílohy

    MaintenanceRecord *-- "*" MaintenanceItem : obsahuje položky
    MaintenanceRecord "0..1" <-- "0..*" MaintenanceReminder : splněno záznamem
    MaintenanceRecord "0..1" <-- "0..*" Attachment : faktura / foto ze servisu
    FuelingRecord "0..1" <-- "0..*" Attachment : foto účtenky

    FuelConsumptionCalculator ..> FuelingRecord : přepočítává spotřebu
    OdometerTimelineValidator ..> Odometer : kontroluje monotónnost
    FileSignatureValidator ..> Attachment : ověřuje magic bytes
```

---

## 3. CQRS Pipeline, dekorátory a infrastrukturní adaptéry

Aplikační vrstva odděluje zápisy (`ICommandHandler`) od čtení (`IQueryHandler`) bez závislosti na externích placených knihovnách. Průřezové starosti řeší DI dekorátory (`LoggingDecorator` a `ValidationDecorator`) a EF Core `SaveChangesInterceptor` komponenty.

```mermaid
classDiagram
    direction TB

    class ICommand~TResponse~ {
        <<interface>>
    }

    class ICommandHandler~TCommand, TResponse~ {
        <<interface>>
        +Handle(TCommand command, CancellationToken ct) Task~Result~TResponse~~
    }

    class IQuery~TResponse~ {
        <<interface>>
    }

    class IQueryHandler~TQuery, TResponse~ {
        <<interface>>
        +Handle(TQuery query, CancellationToken ct) Task~Result~TResponse~~
    }

    class CommandLoggingDecorator~TCommand, TResponse~ {
        -ICommandHandler~TCommand, TResponse~ _innerHandler
        -ILogger _logger
        +Handle(TCommand command, CancellationToken ct) Task~Result~TResponse~~
    }

    class CommandValidationDecorator~TCommand, TResponse~ {
        -ICommandHandler~TCommand, TResponse~ _innerHandler
        -IEnumerable~IValidator~TCommand~~ _validators
        +Handle(TCommand command, CancellationToken ct) Task~Result~TResponse~~
    }

    class ConcreteCommandHandler {
        -IVehicleAccessService _vehicleAccess
        -IUnitOfWork _unitOfWork
        +Handle(TCommand command, CancellationToken ct) Task~Result~TResponse~~
    }

    class IDomainEventHandler~TDomainEvent~ {
        <<interface>>
        +Handle(TDomainEvent domainEvent, CancellationToken ct) Task
    }

    class IDomainEventDispatcher {
        <<interface>>
        +DispatchAsync(IEnumerable~IDomainEvent~ events, CancellationToken ct) Task
    }

    class DomainEventDispatcher {
        -IServiceProvider _serviceProvider
        +DispatchAsync(IEnumerable~IDomainEvent~ events, CancellationToken ct) Task
    }

    class IUnitOfWork {
        <<interface>>
        +SaveChangesAsync(CancellationToken ct) Task~int~
    }

    class ApplicationDbContext {
        +DbSet~User~ Users
        +DbSet~Vehicle~ Vehicles
        +DbSet~FuelingRecord~ FuelingRecords
        +DbSet~MaintenanceRecord~ MaintenanceRecords
        +DbSet~MaintenanceReminder~ MaintenanceReminders
        +DbSet~Attachment~ Attachments
        +SaveChangesAsync(CancellationToken ct) Task~int~
    }

    class AuditableEntityInterceptor {
        -TimeProvider _timeProvider
        +SavingChangesAsync(DbContextEventData eventData, InterceptionResult~int~ result, CancellationToken ct) ValueTask~InterceptionResult~int~~
    }

    class DomainEventsInterceptor {
        -IDomainEventDispatcher _dispatcher
        -List~IDomainEvent~ _pendingEvents
        +SavingChangesAsync(DbContextEventData eventData, InterceptionResult~int~ result, CancellationToken ct) ValueTask~InterceptionResult~int~~
        +SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken ct) ValueTask~int~
        +SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken ct) Task
    }

    class IVehicleAccessService {
        <<interface>>
        +AuthorizeAsync(Guid vehicleId, VehicleAccessLevel level, CancellationToken ct) Task~Result~Vehicle~~
    }

    class IOdometerTimelineService {
        <<interface>>
        +ValidateFuelingOdometerAsync(Vehicle vehicle, DateTimeOffset occurredAtUtc, Odometer candidate, Guid? excludeFuelingId, CancellationToken ct) Task~Result~
        +ValidateMaintenanceOdometerAsync(Vehicle vehicle, DateOnly performedOn, Odometer candidate, Guid? excludeMaintenanceId, CancellationToken ct) Task~Result~
        +SyncVehicleCurrentOdometerAsync(Vehicle vehicle, CancellationToken ct) Task
    }

    class IFileStorage {
        <<interface>>
        +SaveAsync(string storageKey, Stream content, CancellationToken ct) Task
        +OpenReadAsync(string storageKey, CancellationToken ct) Task~Stream?~
        +DeleteIfExistsAsync(string storageKey, CancellationToken ct) Task
    }

    ICommandHandler~TCommand, TResponse~ <|.. CommandLoggingDecorator~TCommand, TResponse~
    ICommandHandler~TCommand, TResponse~ <|.. CommandValidationDecorator~TCommand, TResponse~
    ICommandHandler~TCommand, TResponse~ <|.. ConcreteCommandHandler

    CommandLoggingDecorator~TCommand, TResponse~ --> CommandValidationDecorator~TCommand, TResponse~ : 1. obaluje (vnější)
    CommandValidationDecorator~TCommand, TResponse~ --> ConcreteCommandHandler : 2. obaluje (vnitřní)

    ConcreteCommandHandler --> IVehicleAccessService : ověřuje vlastnictví (anti-IDOR)
    ConcreteCommandHandler --> IOdometerTimelineService : ověřuje časovou osu km
    ConcreteCommandHandler --> IUnitOfWork : ukládá transakci

    IUnitOfWork <|.. ApplicationDbContext
    ApplicationDbContext --> AuditableEntityInterceptor : nastavuje CreatedAtUtc / UpdatedAtUtc
    ApplicationDbContext --> DomainEventsInterceptor : sbírá a publikuje události po commitu
    IDomainEventDispatcher <|.. DomainEventDispatcher
    DomainEventsInterceptor --> IDomainEventDispatcher : volá po SavedChangesAsync
    DomainEventDispatcher --> IDomainEventHandler~TDomainEvent~ : spouští handlery (např. IFileStorage cleanup)
    IDomainEventHandler~TDomainEvent~ ..> IFileStorage : maže osiřelé soubory
```
