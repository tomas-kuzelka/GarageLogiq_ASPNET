using GarageLogiq.Domain.Reminders;
using GarageLogiq.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GarageLogiq.Infrastructure.Persistence.Configurations;

internal sealed class MaintenanceReminderConfiguration : IEntityTypeConfiguration<MaintenanceReminder>
{
    public void Configure(EntityTypeBuilder<MaintenanceReminder> builder)
    {
        builder.ToTable("maintenance_reminders");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.VehicleId).IsRequired();

        builder.Property(r => r.Title)
            .HasMaxLength(ReminderErrors.MaxTitleLength)
            .IsRequired();

        builder.Property(r => r.Category)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(r => r.DueAtOdometer)
            .HasConversion(
                odo => odo.HasValue ? odo.Value.Kilometers : (int?)null,
                value => value.HasValue ? Odometer.Create(value.Value).Value : null)
            .HasColumnName("due_at_odometer_km");

        builder.Property(r => r.DueOnDate);
        builder.Property(r => r.IntervalKilometers).HasColumnName("interval_km");
        builder.Property(r => r.IntervalMonths);

        builder.Property(r => r.Notes)
            .HasMaxLength(ReminderErrors.MaxNotesLength);

        builder.Property(r => r.IsCompleted).IsRequired();
        builder.Property(r => r.CompletedAtUtc);

        builder.Property(r => r.CompletedAtOdometer)
            .HasConversion(
                odo => odo.HasValue ? odo.Value.Kilometers : (int?)null,
                value => value.HasValue ? Odometer.Create(value.Value).Value : null)
            .HasColumnName("completed_at_odometer_km");

        builder.Property(r => r.CreatedAtUtc).IsRequired();
        builder.Property(r => r.UpdatedAtUtc);

        builder.HasIndex(r => new { r.VehicleId, r.IsCompleted });

        builder.HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(r => r.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property<uint>("Version").IsRowVersion();
    }
}
