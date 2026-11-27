using GarageLogiq.Application.Abstractions.Authorization;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Domain.Vehicles;

namespace GarageLogiq.Application.Features.Stats;

/// <summary>
/// Aggregated fuel/energy consumption and cost metrics for a single powertrain fuel type.
/// </summary>
/// <param name="FuelType">The fuel or energy type (<c>Petrol</c>, <c>Diesel</c>, <c>Lpg</c>, <c>Electric</c>, etc.).</param>
/// <param name="Unit">The canonical physical unit (<c>Liters</c>, <c>Kilograms</c>, or <c>KilowattHours</c>).</param>
/// <param name="SessionCount">Total number of recorded fueling/charging sessions.</param>
/// <param name="TotalQuantity">Total quantity dispensed across all sessions.</param>
/// <param name="TotalBaseCost">Total cost settled in the vehicle's base currency.</param>
/// <param name="AverageConsumptionPer100Km">Average consumption per 100 km across closed full-to-full segments, if available.</param>
/// <param name="MinConsumptionPer100Km">Lowest recorded full-to-full segment consumption per 100 km, if available.</param>
/// <param name="MaxConsumptionPer100Km">Highest recorded full-to-full segment consumption per 100 km, if available.</param>
public sealed record FuelTypeStatsResponse(
    string FuelType,
    string Unit,
    int SessionCount,
    decimal TotalQuantity,
    decimal TotalBaseCost,
    decimal? AverageConsumptionPer100Km,
    decimal? MinConsumptionPer100Km,
    decimal? MaxConsumptionPer100Km);

/// <summary>
/// Maintenance expenditure breakdown for a single <c>MaintenanceCategory</c>.
/// </summary>
/// <param name="Category">The maintenance category name.</param>
/// <param name="RecordCount">Number of maintenance records in this category.</param>
/// <param name="TotalBaseCost">Total settled cost in the vehicle's base currency.</param>
/// <param name="SharePercentage">Percentage share (<c>0..100</c>) of total maintenance expenditure.</param>
public sealed record CategoryCostBreakdownResponse(
    string Category,
    int RecordCount,
    decimal TotalBaseCost,
    decimal SharePercentage);

/// <summary>
/// Annual operating expenditure summary in the vehicle's base currency.
/// </summary>
/// <param name="Year">The calendar year.</param>
/// <param name="FuelingBaseCost">Total fueling/charging expenditure during the year.</param>
/// <param name="MaintenanceBaseCost">Total maintenance/service expenditure during the year.</param>
/// <param name="TotalBaseCost">Combined operating expenditure during the year.</param>
public sealed record YearlyCostBreakdownResponse(
    int Year,
    decimal FuelingBaseCost,
    decimal MaintenanceBaseCost,
    decimal TotalBaseCost);

/// <summary>
/// Counts of active maintenance reminders grouped by evaluated urgency state.
/// </summary>
/// <param name="ActiveCount">Total number of uncompleted reminders.</param>
/// <param name="OverdueCount">Number of reminders currently overdue.</param>
/// <param name="DueSoonCount">Number of reminders approaching their due threshold.</param>
/// <param name="UpcomingCount">Number of reminders well ahead of their due threshold.</param>
public sealed record RemindersOverviewResponse(
    int ActiveCount,
    int OverdueCount,
    int DueSoonCount,
    int UpcomingCount);

/// <summary>
/// Comprehensive Total Cost of Ownership (TCO), distance, consumption, and maintenance analytics for a vehicle.
/// </summary>
/// <param name="VehicleId">The vehicle identifier.</param>
/// <param name="BaseCurrency">The 3-letter ISO currency code in which all cost totals are denominated.</param>
/// <param name="InitialOdometerKm">The starting odometer reading in kilometers.</param>
/// <param name="CurrentOdometerKm">The current odometer reading in kilometers.</param>
/// <param name="TrackedDistanceKm">Total distance tracked since <paramref name="InitialOdometerKm"/>.</param>
/// <param name="FuelingRecordCount">Total number of fueling/charging records.</param>
/// <param name="MaintenanceRecordCount">Total number of maintenance records.</param>
/// <param name="TotalFuelingCost">Total fueling/charging cost in <paramref name="BaseCurrency"/>.</param>
/// <param name="TotalMaintenanceCost">Total maintenance/service cost in <paramref name="BaseCurrency"/>.</param>
/// <param name="TotalOperatingCost">Combined fueling and maintenance cost in <paramref name="BaseCurrency"/>.</param>
/// <param name="FuelCostPerKilometer">Fueling cost per tracked kilometer, or <see langword="null"/> when tracked distance is 0.</param>
/// <param name="MaintenanceCostPerKilometer">Maintenance cost per tracked kilometer, or <see langword="null"/> when tracked distance is 0.</param>
/// <param name="TotalCostPerKilometer">Combined TCO per tracked kilometer, or <see langword="null"/> when tracked distance is 0.</param>
/// <param name="FuelByType">Consumption and expenditure breakdown per fuel/energy type.</param>
/// <param name="MaintenanceByCategory">Maintenance expenditure breakdown per category.</param>
/// <param name="YearlyCosts">Chronological annual expenditure breakdown.</param>
/// <param name="RemindersOverview">Summary of active reminder urgency counts.</param>
public sealed record VehicleStatsResponse(
    Guid VehicleId,
    string BaseCurrency,
    int InitialOdometerKm,
    int CurrentOdometerKm,
    int TrackedDistanceKm,
    int FuelingRecordCount,
    int MaintenanceRecordCount,
    decimal TotalFuelingCost,
    decimal TotalMaintenanceCost,
    decimal TotalOperatingCost,
    decimal? FuelCostPerKilometer,
    decimal? MaintenanceCostPerKilometer,
    decimal? TotalCostPerKilometer,
    IReadOnlyList<FuelTypeStatsResponse> FuelByType,
    IReadOnlyList<CategoryCostBreakdownResponse> MaintenanceByCategory,
    IReadOnlyList<YearlyCostBreakdownResponse> YearlyCosts,
    RemindersOverviewResponse RemindersOverview);

/// <summary>
/// Query to compute Total Cost of Ownership (TCO), consumption, and reminder statistics for a single vehicle.
/// </summary>
/// <param name="VehicleId">The target vehicle identifier.</param>
public sealed record GetVehicleStatsQuery(Guid VehicleId) : IQuery<VehicleStatsResponse>;

internal sealed class GetVehicleStatsQueryHandler(
    IVehicleAccessService vehicleAccessService,
    IVehicleStatsQueryService statsQueryService,
    TimeProvider timeProvider) : IQueryHandler<GetVehicleStatsQuery, VehicleStatsResponse>
{
    public async Task<Result<VehicleStatsResponse>> HandleAsync(
        GetVehicleStatsQuery query,
        CancellationToken cancellationToken = default)
    {
        Result<Vehicle> vehicleResult = await vehicleAccessService.GetAuthorizedVehicleAsync(
            query.VehicleId,
            VehicleAccessLevel.Read,
            cancellationToken);

        if (vehicleResult.IsFailure)
        {
            return Result.Failure<VehicleStatsResponse>(vehicleResult.Error);
        }

        DateOnly todayUtc = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        VehicleStatsResponse stats = await statsQueryService.GetVehicleStatsAsync(
            vehicleResult.Value,
            todayUtc,
            cancellationToken);

        return Result.Success(stats);
    }
}
