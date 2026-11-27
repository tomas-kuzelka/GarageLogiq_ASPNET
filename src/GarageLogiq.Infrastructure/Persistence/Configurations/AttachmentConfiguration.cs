using GarageLogiq.Domain.Attachments;
using GarageLogiq.Domain.Fuelings;
using GarageLogiq.Domain.Maintenance;
using GarageLogiq.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GarageLogiq.Infrastructure.Persistence.Configurations;

internal sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("attachments", table =>
        {
            table.HasCheckConstraint(
                "ck_attachments_single_parent",
                "(maintenance_record_id IS NOT NULL AND fueling_record_id IS NULL) OR (maintenance_record_id IS NULL AND fueling_record_id IS NOT NULL)");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.VehicleId).IsRequired();
        builder.Property(a => a.MaintenanceRecordId);
        builder.Property(a => a.FuelingRecordId);

        builder.Property(a => a.OriginalFileName)
            .HasMaxLength(AttachmentErrors.MaxFileNameLength)
            .IsRequired();

        builder.Property(a => a.ContentType)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(a => a.SizeBytes).IsRequired();

        builder.Property(a => a.StorageKey)
            .HasMaxLength(260)
            .IsRequired();

        builder.Property(a => a.Sha256Checksum)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(a => a.UploadedAtUtc).IsRequired();

        builder.HasIndex(a => a.StorageKey).IsUnique();
        builder.HasIndex(a => a.MaintenanceRecordId);
        builder.HasIndex(a => a.FuelingRecordId);

        builder.HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(a => a.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<MaintenanceRecord>()
            .WithMany()
            .HasForeignKey(a => a.MaintenanceRecordId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<FuelingRecord>()
            .WithMany()
            .HasForeignKey(a => a.FuelingRecordId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
