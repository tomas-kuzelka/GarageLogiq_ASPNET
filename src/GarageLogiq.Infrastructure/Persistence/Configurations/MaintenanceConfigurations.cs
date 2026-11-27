using GarageLogiq.Domain.Common;
using GarageLogiq.Domain.Maintenance;
using GarageLogiq.Domain.Reminders;
using GarageLogiq.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GarageLogiq.Infrastructure.Persistence.Configurations;

internal sealed class MaintenanceRecordConfiguration : IEntityTypeConfiguration<MaintenanceRecord>
{
    public void Configure(EntityTypeBuilder<MaintenanceRecord> builder)
    {
        builder.ToTable("maintenance_records");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.VehicleId).IsRequired();
        builder.Property(m => m.CompletedReminderId);
        builder.Property(m => m.PerformedOn).IsRequired();

        builder.Property(m => m.Odometer)
            .HasConversion(
                odometer => odometer.Kilometers,
                value => Odometer.Create(value).Value)
            .HasColumnName("odometer_km")
            .IsRequired();

        builder.Property(m => m.Category)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(m => m.Title)
            .HasMaxLength(MaintenanceErrors.MaxTitleLength)
            .IsRequired();

        builder.ComplexProperty(m => m.Cost, cost =>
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

        builder.Property(m => m.WorkshopName)
            .HasMaxLength(MaintenanceErrors.MaxWorkshopNameLength);

        builder.Property(m => m.Notes)
            .HasMaxLength(MaintenanceErrors.MaxNotesLength);

        builder.Property(m => m.CreatedAtUtc).IsRequired();
        builder.Property(m => m.UpdatedAtUtc);

        builder.HasIndex(m => new { m.VehicleId, m.PerformedOn });
        builder.HasIndex(m => new { m.VehicleId, m.Category });

        builder.HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(m => m.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<MaintenanceReminder>()
            .WithMany()
            .HasForeignKey(m => m.CompletedReminderId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(m => m.Items)
            .WithOne()
            .HasForeignKey(i => i.MaintenanceRecordId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(m => m.Items)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Property<uint>("Version").IsRowVersion();
    }
}

internal sealed class MaintenanceItemConfiguration : IEntityTypeConfiguration<MaintenanceItem>
{
    public void Configure(EntityTypeBuilder<MaintenanceItem> builder)
    {
        builder.ToTable("maintenance_items");

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.MaintenanceRecordId).IsRequired();

        builder.Property(i => i.Name)
            .HasMaxLength(MaintenanceErrors.MaxItemNameLength)
            .IsRequired();

        builder.Property(i => i.OriginalAmount)
            .HasPrecision(12, 2)
            .IsRequired();

        builder.Property(i => i.PartNumber)
            .HasMaxLength(MaintenanceErrors.MaxPartNumberLength);

        builder.Property(i => i.SortOrder).IsRequired();

        builder.HasIndex(i => new { i.MaintenanceRecordId, i.SortOrder });
    }
}
