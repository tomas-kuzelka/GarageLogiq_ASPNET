namespace GarageLogiq.Domain.Fuelings;

/// <summary>
/// Pure domain service that computes accurate full-to-full (<c>plná–plná</c>) fuel/energy consumption
/// per 100 km across an ordered sequence of <see cref="FuelingRecord"/> entries of a single fuel type.
/// </summary>
public static class FuelConsumptionCalculator
{
    /// <summary>
    /// Recalculates <see cref="FuelingRecord.ConsumptionPer100Km"/> in-place for all provided records,
    /// grouping independently by <see cref="FuelingRecord.FuelType"/> so dual-fuel vehicles (LPG, PHEV)
    /// maintain separate, uncorrupted consumption chains per energy source.
    /// </summary>
    /// <param name="records">The fueling records belonging to a single vehicle.</param>
    public static void RecalculateAll(IEnumerable<FuelingRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        foreach (IGrouping<Vehicles.FuelType, FuelingRecord> fuelGroup in records.GroupBy(r => r.FuelType))
        {
            IOrderedEnumerable<FuelingRecord> chronological = fuelGroup
                .OrderBy(r => r.FueledAtUtc)
                .ThenBy(r => r.Odometer.Kilometers)
                .ThenBy(r => r.Id);

            RecalculateSingleFuelChain(chronological);
        }
    }

    private static void RecalculateSingleFuelChain(IEnumerable<FuelingRecord> chronologicalRecords)
    {
        int? baselineFullTankOdometerKm = null;
        decimal accumulatedQuantity = 0m;

        foreach (FuelingRecord record in chronologicalRecords)
        {
            if (record.MissedPreviousFueling)
            {
                // Chain since any prior full tank is intentionally broken due to an unlogged receipt.
                record.SetCalculatedConsumption(null);
                baselineFullTankOdometerKm = record.IsFullTank ? record.Odometer.Kilometers : null;
                accumulatedQuantity = 0m;
                continue;
            }

            if (!baselineFullTankOdometerKm.HasValue)
            {
                // First full tank establishes the 100% reference baseline; preceding partial top-ups cannot form a closed segment.
                record.SetCalculatedConsumption(null);
                if (record.IsFullTank)
                {
                    baselineFullTankOdometerKm = record.Odometer.Kilometers;
                    accumulatedQuantity = 0m;
                }

                continue;
            }

            accumulatedQuantity += record.Quantity;

            if (!record.IsFullTank)
            {
                // Partial fill-up: keep accumulating dispensed quantity until the next full tank closes the segment.
                record.SetCalculatedConsumption(null);
                continue;
            }

            int distanceKm = record.Odometer.Kilometers - baselineFullTankOdometerKm.Value;
            if (distanceKm > 0)
            {
                decimal per100Km = Math.Round(
                    (accumulatedQuantity / distanceKm) * 100m,
                    2,
                    MidpointRounding.AwayFromZero);

                record.SetCalculatedConsumption(per100Km);
            }
            else
            {
                record.SetCalculatedConsumption(null);
            }

            baselineFullTankOdometerKm = record.Odometer.Kilometers;
            accumulatedQuantity = 0m;
        }
    }
}
