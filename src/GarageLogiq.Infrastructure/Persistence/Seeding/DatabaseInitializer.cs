using GarageLogiq.Application.Abstractions.Authentication;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Fuelings;
using GarageLogiq.Domain.Maintenance;
using GarageLogiq.Domain.Reminders;
using GarageLogiq.Domain.Users;
using GarageLogiq.Domain.Vehicles;
using GarageLogiq.Infrastructure.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GarageLogiq.Infrastructure.Persistence.Seeding;

/// <summary>
/// Coordinates automatic EF Core database migrations and idempotent development sample-data seeding at application startup.
/// </summary>
public static partial class DatabaseInitializer
{
    /// <summary>
    /// Applies pending EF Core migrations and optionally seeds development accounts and sample garage data
    /// according to <see cref="DatabaseOptions"/>.
    /// </summary>
    /// <param name="services">The root application service provider.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A task representing the asynchronous initialization operation.</returns>
    public static async Task InitializeDatabaseAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        using IServiceScope scope = services.CreateScope();
        IServiceProvider sp = scope.ServiceProvider;

        DatabaseOptions options = sp.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        ILogger logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("GarageLogiq.DatabaseInitializer");
        ApplicationDbContext dbContext = sp.GetRequiredService<ApplicationDbContext>();

        if (options.ApplyMigrationsOnStartup)
        {
            LogApplyingMigrations(logger);
            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        if (options.SeedDevelopmentData)
        {
            IPasswordHasher passwordHasher = sp.GetRequiredService<IPasswordHasher>();
            TimeProvider timeProvider = sp.GetRequiredService<TimeProvider>();
            await SeedSampleDataIfEmptyAsync(dbContext, passwordHasher, timeProvider, logger, cancellationToken);
        }
    }

    /// <summary>
    /// Seeds the default <c>Admin</c> user and a rich <c>Demo</c> user garage if no users exist yet (idempotent).
    /// </summary>
    /// <param name="dbContext">The EF Core database context.</param>
    /// <param name="passwordHasher">The cryptographic password hasher.</param>
    /// <param name="timeProvider">The system time provider.</param>
    /// <param name="logger">The structured logger.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A task representing the asynchronous seed operation.</returns>
    public static async Task SeedSampleDataIfEmptyAsync(
        ApplicationDbContext dbContext,
        IPasswordHasher passwordHasher,
        TimeProvider timeProvider,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        if (await dbContext.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        DateOnly todayUtc = DateOnly.FromDateTime(nowUtc.UtcDateTime);
        CurrencyCode czk = CurrencyCode.Create("CZK").Value;

        // 1. Default Administrator & Demo User
        User admin = User.Register(
            Email.Create("admin@garagelogiq.cz").Value,
            passwordHasher.Hash("AdminPass123!"),
            "Systémový Administrátor",
            nowUtc,
            UserRole.Admin,
            emailConfirmed: true).Value;

        User demoUser = User.Register(
            Email.Create("demo@garagelogiq.cz").Value,
            passwordHasher.Hash("DemoPass123!"),
            "Tomáš Dvořák",
            nowUtc,
            UserRole.User,
            emailConfirmed: true).Value;

        dbContext.Users.AddRange(admin, demoUser);

        // 2. Vehicle 1: Škoda Octavia IV Combi 2.0 TDI (Diesel, CZK)
        Vehicle octavia = Vehicle.Create(
            demoUser.Id,
            "Škoda Octavia Combi TDI",
            "Škoda",
            "Octavia IV 2.0 TDI",
            2022,
            LicensePlate.Create("5A9 2468").Value,
            Vin.Create("TMBJJ7NX4NY012345").Value,
            FuelType.Diesel,
            secondaryFuelType: null,
            czk,
            Odometer.Create(45_000).Value,
            "Hlavní rodinné a dálniční vozidlo",
            nowUtc).Value;

        // Fueling history for Octavia (including partial foreign EUR refueling in Austria)
        FuelingRecord octF1 = FuelingRecord.Create(
            octavia,
            nowUtc.AddDays(-60),
            Odometer.Create(45_000).Value,
            FuelType.Diesel,
            50.00m,
            CostEntry.Create(1850.00m, "CZK", null, czk).Value,
            isFullTank: true,
            missedPreviousFueling: false,
            "Orlen Benzina Praha",
            "Výchozí plná nádrž",
            nowUtc).Value;

        FuelingRecord octF2 = FuelingRecord.Create(
            octavia,
            nowUtc.AddDays(-40),
            Odometer.Create(45_550).Value,
            FuelType.Diesel,
            22.00m,
            CostEntry.Create(36.30m, "EUR", 918.40m, czk).Value,
            isFullTank: false,
            missedPreviousFueling: false,
            "OMV Linz",
            "Částečné dotankování cestou do Alp",
            nowUtc).Value;

        FuelingRecord octF3 = FuelingRecord.Create(
            octavia,
            nowUtc.AddDays(-32),
            Odometer.Create(46_000).Value,
            FuelType.Diesel,
            31.00m,
            CostEntry.Create(1159.40m, "CZK", null, czk).Value,
            isFullTank: true,
            missedPreviousFueling: false,
            "MOL České Budějovice",
            null,
            nowUtc).Value;

        FuelingRecord octF4 = FuelingRecord.Create(
            octavia,
            nowUtc.AddDays(-7),
            Odometer.Create(46_850).Value,
            FuelType.Diesel,
            44.20m,
            CostEntry.Create(1657.50m, "CZK", null, czk).Value,
            isFullTank: true,
            missedPreviousFueling: false,
            "EuroOil Brno",
            "Bez biosložky",
            nowUtc).Value;

        FuelingRecord[] octaviaFuelings = [octF1, octF2, octF3, octF4];
        FuelConsumptionCalculator.RecalculateAll(octaviaFuelings);
        octavia.AdvanceOdometerIfHigher(octF4.Odometer);

        // Itemized Maintenance records for Octavia
        MaintenanceRecord octOilService = MaintenanceRecord.Create(
            octavia,
            todayUtc.AddDays(-45),
            Odometer.Create(45_400).Value,
            MaintenanceCategory.OilChange,
            "Pravidelná výměna oleje a všech filtrů",
            originalAmount: null,
            originalCurrencyCode: "CZK",
            baseAmount: null,
            workshopName: "Auto Jarov Praha",
            notes: "Použit originální olej VW 504/507 0W-30",
            itemDrafts:
            [
                new MaintenanceItemDraft("Motorový olej VW 0W-30 (5L)", 1690.00m, "G S55 545 M4"),
                new MaintenanceItemDraft("Olejový filtr MANN", 380.00m, "HU 7020 z"),
                new MaintenanceItemDraft("Kabinový filtr s aktivním uhlím", 540.00m, "CUK 26 009"),
                new MaintenanceItemDraft("Práce servisu", 1600.00m)
            ],
            completedReminderId: null,
            todayUtc).Value;

        MaintenanceRecord octTireSwap = MaintenanceRecord.Create(
            octavia,
            todayUtc.AddDays(-14),
            Odometer.Create(46_500).Value,
            MaintenanceCategory.Tires,
            "Přezutí na zimní sadu + vyvážení",
            originalAmount: 1290.00m,
            originalCurrencyCode: "CZK",
            baseAmount: null,
            workshopName: "Pneuservis Chodov",
            notes: "Vzorek zimních pneu 6.8 mm",
            itemDrafts: null,
            completedReminderId: null,
            todayUtc).Value;

        // Reminders for Octavia (Upcoming, DueSoon, Overdue)
        MaintenanceReminder octOilReminder = MaintenanceReminder.Create(
            octavia,
            "Příští výměna oleje a filtru",
            MaintenanceCategory.OilChange,
            Odometer.Create(60_400).Value,
            todayUtc.AddDays(-45).AddMonths(12),
            intervalKilometers: 15_000,
            intervalMonths: 12,
            notes: "Interval 15 000 km / 1 rok",
            todayUtc).Value;

        MaintenanceReminder octStkReminder = MaintenanceReminder.Create(
            octavia,
            "Pravidelná prohlídka STK a emise",
            MaintenanceCategory.InspectionStk,
            dueAtOdometer: null,
            dueOnDate: todayUtc.AddDays(18), // DueSoon!
            intervalKilometers: null,
            intervalMonths: 24,
            notes: "Vzít velký TP / ORV",
            todayUtc).Value;

        MaintenanceReminder octBrakesReminder = MaintenanceReminder.Create(
            octavia,
            "Výměna brzdové kapaliny DOT 4",
            MaintenanceCategory.Brakes,
            dueAtOdometer: Odometer.Create(46_500).Value, // Overdue (< 46,850 km)!
            dueOnDate: null,
            intervalKilometers: null,
            intervalMonths: 24,
            notes: null,
            todayUtc).Value;

        // 3. Vehicle 2: Škoda Superb iV Plug-in Hybrid (Petrol + Electric dual-fuel)
        Vehicle superbPhev = Vehicle.Create(
            demoUser.Id,
            "Škoda Superb iV PHEV",
            "Škoda",
            "Superb iV Laurin & Klement",
            2024,
            LicensePlate.Create("7AF 1357").Value,
            Vin.Create("TMBJW7NP6R7054321").Value,
            FuelType.Petrol,
            FuelType.Electric,
            czk,
            Odometer.Create(12_000).Value,
            "Plug-in hybrid – denní nabíjení doma + benzín na delší trasy",
            nowUtc).Value;

        FuelingRecord supE1 = FuelingRecord.Create(
            superbPhev,
            nowUtc.AddDays(-20),
            Odometer.Create(12_000).Value,
            FuelType.Electric,
            19.50m,
            CostEntry.Create(117.00m, "CZK", null, czk).Value,
            isFullTank: true,
            missedPreviousFueling: false,
            "Domácí Wallbox",
            null,
            nowUtc).Value;

        FuelingRecord supE2 = FuelingRecord.Create(
            superbPhev,
            nowUtc.AddDays(-18),
            Odometer.Create(12_110).Value,
            FuelType.Electric,
            18.70m,
            CostEntry.Create(112.20m, "CZK", null, czk).Value,
            isFullTank: true,
            missedPreviousFueling: false,
            "Domácí Wallbox",
            null,
            nowUtc).Value;

        FuelConsumptionCalculator.RecalculateAll([supE1, supE2]);
        superbPhev.AdvanceOdometerIfHigher(supE2.Odometer);

        dbContext.Vehicles.AddRange(octavia, superbPhev);
        dbContext.FuelingRecords.AddRange([.. octaviaFuelings, supE1, supE2]);
        dbContext.MaintenanceRecords.AddRange(octOilService, octTireSwap);
        dbContext.MaintenanceReminders.AddRange(octOilReminder, octStkReminder, octBrakesReminder);

        // Clear domain events generated during initial seeding
        admin.ClearDomainEvents();
        demoUser.ClearDomainEvents();
        octavia.ClearDomainEvents();
        superbPhev.ClearDomainEvents();

        await dbContext.SaveChangesAsync(cancellationToken);
        LogDevelopmentSeedCompleted(logger);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying pending PostgreSQL EF Core migrations...")]
    private static partial void LogApplyingMigrations(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded default Admin (admin@garagelogiq.cz) and Demo user (demo@garagelogiq.cz) sample garage.")]
    private static partial void LogDevelopmentSeedCompleted(ILogger logger);
}
