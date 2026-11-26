using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Users;
using GarageLogiq.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GarageLogiq.Infrastructure.Persistence.Configurations;

internal sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("vehicles");

        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();

        builder.Property(v => v.OwnerId).IsRequired();

        builder.Property(v => v.Name)
            .HasMaxLength(VehicleErrors.MaxNameLength)
            .IsRequired();

        builder.Property(v => v.Make)
            .HasMaxLength(VehicleErrors.MaxMakeLength)
            .IsRequired();

        builder.Property(v => v.Model)
            .HasMaxLength(VehicleErrors.MaxModelLength)
            .IsRequired();

        builder.Property(v => v.ManufactureYear).IsRequired();

        builder.Property(v => v.LicensePlate)
            .HasConversion(
                plate => plate == null ? null : plate.Value,
                value => value == null ? null : LicensePlate.Create(value).Value)
            .HasMaxLength(15);

        builder.Property(v => v.Vin)
            .HasConversion(
                vin => vin == null ? null : vin.Value,
                value => value == null ? null : Vin.Create(value).Value)
            .HasMaxLength(17);

        builder.HasIndex(v => new { v.OwnerId, v.Vin })
            .IsUnique()
            .HasFilter("vin IS NOT NULL");

        builder.Property(v => v.PrimaryFuelType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(v => v.SecondaryFuelType)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(v => v.BaseCurrency)
            .HasConversion(
                currency => currency.Value,
                value => CurrencyCode.Create(value).Value)
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(v => v.InitialOdometer)
            .HasConversion(
                odometer => odometer.Kilometers,
                value => Odometer.Create(value).Value)
            .HasColumnName("initial_odometer_km")
            .IsRequired();

        builder.Property(v => v.CurrentOdometer)
            .HasConversion(
                odometer => odometer.Kilometers,
                value => Odometer.Create(value).Value)
            .HasColumnName("current_odometer_km")
            .IsRequired();

        builder.Property(v => v.IsArchived).IsRequired();

        builder.Property(v => v.Notes)
            .HasMaxLength(VehicleErrors.MaxNotesLength);

        builder.Property(v => v.CreatedAtUtc).IsRequired();
        builder.Property(v => v.UpdatedAtUtc);

        builder.HasIndex(v => new { v.OwnerId, v.IsArchived });

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(v => v.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property<uint>("Version").IsRowVersion();
    }
}
