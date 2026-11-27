using GarageLogiq.Application.Abstractions.Repositories;
using GarageLogiq.Application.Features.Attachments;
using GarageLogiq.Domain.Attachments;
using Microsoft.EntityFrameworkCore;

namespace GarageLogiq.Infrastructure.Persistence.Repositories;

internal sealed class AttachmentRepository(ApplicationDbContext dbContext) : IAttachmentRepository
{
    public Task<Attachment?> GetByIdAsync(
        Guid vehicleId,
        Guid attachmentId,
        CancellationToken cancellationToken = default) =>
        dbContext.Attachments
            .FirstOrDefaultAsync(a => a.VehicleId == vehicleId && a.Id == attachmentId, cancellationToken);

    public Task<bool> MaintenanceExistsAsync(
        Guid vehicleId,
        Guid maintenanceRecordId,
        CancellationToken cancellationToken = default) =>
        dbContext.MaintenanceRecords
            .AsNoTracking()
            .AnyAsync(m => m.VehicleId == vehicleId && m.Id == maintenanceRecordId, cancellationToken);

    public Task<bool> FuelingExistsAsync(
        Guid vehicleId,
        Guid fuelingRecordId,
        CancellationToken cancellationToken = default) =>
        dbContext.FuelingRecords
            .AsNoTracking()
            .AnyAsync(f => f.VehicleId == vehicleId && f.Id == fuelingRecordId, cancellationToken);

    public Task<int> CountForMaintenanceAsync(
        Guid maintenanceRecordId,
        CancellationToken cancellationToken = default) =>
        dbContext.Attachments
            .AsNoTracking()
            .CountAsync(a => a.MaintenanceRecordId == maintenanceRecordId, cancellationToken);

    public Task<int> CountForFuelingAsync(
        Guid fuelingRecordId,
        CancellationToken cancellationToken = default) =>
        dbContext.Attachments
            .AsNoTracking()
            .CountAsync(a => a.FuelingRecordId == fuelingRecordId, cancellationToken);

    public async Task<List<AttachmentResponse>> GetForMaintenanceAsync(
        Guid vehicleId,
        Guid maintenanceRecordId,
        CancellationToken cancellationToken = default)
    {
        List<Attachment> list = await dbContext.Attachments
            .AsNoTracking()
            .Where(a => a.VehicleId == vehicleId && a.MaintenanceRecordId == maintenanceRecordId)
            .OrderByDescending(a => a.UploadedAtUtc)
            .ToListAsync(cancellationToken);

        return list.Select(AttachmentResponse.FromDomain).ToList();
    }

    public async Task<List<AttachmentResponse>> GetForFuelingAsync(
        Guid vehicleId,
        Guid fuelingRecordId,
        CancellationToken cancellationToken = default)
    {
        List<Attachment> list = await dbContext.Attachments
            .AsNoTracking()
            .Where(a => a.VehicleId == vehicleId && a.FuelingRecordId == fuelingRecordId)
            .OrderByDescending(a => a.UploadedAtUtc)
            .ToListAsync(cancellationToken);

        return list.Select(AttachmentResponse.FromDomain).ToList();
    }

    public void Add(Attachment attachment) => dbContext.Attachments.Add(attachment);

    public void Remove(Attachment attachment) => dbContext.Attachments.Remove(attachment);
}
