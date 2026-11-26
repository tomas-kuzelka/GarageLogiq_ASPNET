using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Fuelings;
using GarageLogiq.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GarageLogiq.Infrastructure.Persistence.Configurations;

internal sealed class FuelingRecordConfiguration : IEntityTypeConfiguration<FuelingRecord>
{
    public void Configure(EntityTypeBuilder<FuelingRecord> builder)
    {
        builder.ToTable("fueling_records");

        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.VehicleId).IsRequired();
        builder.Property(f => f.FueledAtUtc).IsRequired();

        builder.Property(f => f.Odometer)
            .HasConversion(
                odometer => odometer.Kilometers,
                value => Odometer.Create(value).Value)
            .HasColumnName("odometer_km")
            .IsRequired();

        builder.Property(f => f.FuelType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(f => f.Unit)
            .HasConversion<string>()
            .HasMaxLength(24)
            .IsRequired();

        builder.Property(f => f.Quantity)
            .HasPrecision(10, 3)
            .IsRequired();

        builder.Property(f => f.UnitPrice)
            .HasPrecision(12, 3)
            .IsRequired();

        builder.ComplexProperty(f => f.Cost, cost =>
        {
            cost.Property(c => c.OriginalAmount)
                .HasColumnName("original_amount")
                .HasPrecision(12, 2)
                .IsRequired();

            cost.Property(c => c.OriginalCurrency)
                .HasConversion(
                    currency => currency.Value,
                    value => CurrencyCode.Create(value).Value)
                .HasColumnName("original_currency")
                .HasMaxLength(3)
                .IsRequired();

            cost.Property(c => c.BaseAmount)
                .HasColumnName("base_amount")
                .HasPrecision(12, 2)
                .IsRequired();
        });

        builder.Property(f => f.IsFullTank).IsRequired();
        builder.Property(f => f.MissedPreviousFueling).IsRequired();

        builder.Property(f => f.ConsumptionPer100Km)
            .HasPrecision(8, 2);

        builder.Property(f => f.StationName)
            .HasMaxLength(FuelingErrors.MaxStationNameLength);

        builder.Property(f => f.Notes)
            .HasMaxLength(FuelingErrors.MaxNotesLength);

        builder.Property(f => f.CreatedAtUtc).IsRequired();
        builder.Property(f => f.UpdatedAtUtc);

        builder.HasIndex(f => new { f.VehicleId, f.FueledAtUtc });
        builder.HasIndex(f => new { f.VehicleId, f.FuelType, f.FueledAtUtc });

        builder.HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(f => f.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property<uint>("Version").IsRowVersion();
    }
}
