using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Maintenance;
using GarageLogiq.Domain.Reminders;
using GarageLogiq.Domain.Vehicles;
using Shouldly;
using Xunit;

namespace GarageLogiq.UnitTests.Reminders;

public sealed class ReminderDomainTests
{
    private static readonly CurrencyCode Czk = CurrencyCode.Create("CZK").Value;
    private static readonly DateOnly Today = new(2026, 11, 27);

    [Fact]
    public void Create_WithIntervalsOnly_ShouldDeriveInitialDueTargetsFromVehicleOdometerAndToday()
    {
        Vehicle vehicle = CreateVehicle(currentKm: 40_000);

        Result<MaintenanceReminder> result = MaintenanceReminder.Create(
            vehicle,
            "Výměna motorového oleje",
            MaintenanceCategory.OilChange,
            dueAtOdometer: null,
            dueOnDate: null,
            intervalKilometers: 15_000,
            intervalMonths: 12,
            notes: null,
            todayUtc: Today);

        result.IsSuccess.ShouldBeTrue();
        MaintenanceReminder reminder = result.Value;
        reminder.IsRecurring.ShouldBeTrue();
        reminder.DueAtOdometer!.Value.Kilometers.ShouldBe(55_000);
        reminder.DueOnDate.ShouldBe(Today.AddMonths(12));
    }

    [Fact]
    public void Create_WithoutAnyTriggerOrInterval_ShouldFailWithMissingDueTrigger()
    {
        Vehicle vehicle = CreateVehicle(currentKm: 40_000);

        Result<MaintenanceReminder> result = MaintenanceReminder.Create(
            vehicle,
            "Neúplná připomínka",
            MaintenanceCategory.RegularService,
            dueAtOdometer: null,
            dueOnDate: null,
            intervalKilometers: null,
            intervalMonths: null,
            notes: null,
            todayUtc: Today);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(ReminderErrors.MissingDueTrigger);
    }

    [Fact]
    public void EvaluateStatus_ShouldClassifyUpcomingDueSoonOverdueAndCompletedAccurately()
    {
        Vehicle vehicle = CreateVehicle(currentKm: 50_000);

        MaintenanceReminder reminder = MaintenanceReminder.Create(
            vehicle,
            "STK a emise",
            MaintenanceCategory.InspectionStk,
            dueAtOdometer: Odometer.Create(60_000).Value,
            dueOnDate: Today.AddDays(60),
            intervalKilometers: null,
            intervalMonths: 24,
            notes: null,
            todayUtc: Today).Value;

        // Well ahead of both 60,000 km and +60 days -> Upcoming
        reminder.EvaluateStatus(Odometer.Create(50_000).Value, Today).ShouldBe(ReminderStatus.Upcoming);

        // Within 1,000 km warning window -> DueSoon
        reminder.EvaluateStatus(Odometer.Create(59_200).Value, Today).ShouldBe(ReminderStatus.DueSoon);

        // Within 30-day calendar warning window -> DueSoon
        reminder.EvaluateStatus(Odometer.Create(50_000).Value, Today.AddDays(35)).ShouldBe(ReminderStatus.DueSoon);

        // Reached target mileage -> Overdue
        reminder.EvaluateStatus(Odometer.Create(60_000).Value, Today).ShouldBe(ReminderStatus.Overdue);

        // Passed target date -> Overdue
        reminder.EvaluateStatus(Odometer.Create(50_000).Value, Today.AddDays(61)).ShouldBe(ReminderStatus.Overdue);
    }

    [Fact]
    public void Complete_OnRecurringReminder_ShouldProduceNextCycleAndRejectDoubleCompletion()
    {
        Vehicle vehicle = CreateVehicle(currentKm: 50_000);
        MaintenanceReminder reminder = MaintenanceReminder.Create(
            vehicle,
            "Olej + filtr",
            MaintenanceCategory.OilChange,
            dueAtOdometer: Odometer.Create(65_000).Value,
            dueOnDate: new DateOnly(2027, 5, 1),
            intervalKilometers: 15_000,
            intervalMonths: 12,
            notes: "5W-30",
            todayUtc: Today).Value;

        var serviceDate = new DateOnly(2027, 4, 15);
        Odometer serviceOdo = Odometer.Create(64_200).Value;

        Result<MaintenanceReminder?> completion = reminder.Complete(serviceDate, serviceOdo, DateTimeOffset.UtcNow);

        completion.IsSuccess.ShouldBeTrue();
        reminder.IsCompleted.ShouldBeTrue();
        reminder.EvaluateStatus(serviceOdo, serviceDate).ShouldBe(ReminderStatus.Completed);

        MaintenanceReminder? nextCycle = completion.Value;
        nextCycle.ShouldNotBeNull();
        nextCycle.IsCompleted.ShouldBeFalse();
        nextCycle.DueAtOdometer!.Value.Kilometers.ShouldBe(79_200);
        nextCycle.DueOnDate.ShouldBe(new DateOnly(2028, 4, 15));

        reminder.Complete(serviceDate, serviceOdo, DateTimeOffset.UtcNow)
            .Error.ShouldBe(ReminderErrors.AlreadyCompleted);
    }

    private static Vehicle CreateVehicle(int currentKm) =>
        Vehicle.Create(
            Guid.CreateVersion7(),
            "Octavia",
            "Škoda",
            "Octavia",
            2022,
            null,
            null,
            FuelType.Petrol,
            null,
            Czk,
            Odometer.Create(currentKm).Value,
            null,
            DateTimeOffset.UtcNow).Value;
}
