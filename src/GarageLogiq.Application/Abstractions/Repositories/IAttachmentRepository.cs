using GarageLogiq.Application.Features.Attachments;
using GarageLogiq.Domain.Attachments;

namespace GarageLogiq.Application.Abstractions.Repositories;

/// <summary>
/// Repository abstraction for persisting and querying <see cref="Attachment"/> metadata records.
/// </summary>
public interface IAttachmentRepository
{
    /// <summary>Retrieves a tracked attachment belonging to the specified vehicle.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="attachmentId">The attachment identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The tracked <see cref="Attachment"/> or <see langword="null"/>.</returns>
    Task<Attachment?> GetByIdAsync(
        Guid vehicleId,
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    /// <summary>Verifies whether a maintenance record exists under the specified vehicle.</summary>
    /// <param name="vehicleId">The vehicle identifier.</param>
    /// <param name="maintenanceRecordId">The maintenance record identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns><see langword="true"/> if the maintenance record exists; otherwise, <see langword="false"/>.</returns>
    Task<bool> MaintenanceExistsAsync(
        Guid vehicleId,
        Guid maintenanceRecordId,
        CancellationToken cancellationToken = default);

    /// <summary>Verifies whether a fueling record exists under the specified vehicle.</summary>
    /// <param name="vehicleId">The vehicle identifier.</param>
    /// <param name="fuelingRecordId">The fueling record identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns><see langword="true"/> if the fueling record exists; otherwise, <see langword="false"/>.</returns>
    Task<bool> FuelingExistsAsync(
        Guid vehicleId,
        Guid fuelingRecordId,
        CancellationToken cancellationToken = default);

    /// <summary>Returns the current number of attachments linked to a maintenance record.</summary>
    /// <param name="maintenanceRecordId">The maintenance record identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The attachment count.</returns>
    Task<int> CountForMaintenanceAsync(Guid maintenanceRecordId, CancellationToken cancellationToken = default);

    /// <summary>Returns the current number of attachments linked to a fueling record.</summary>
    /// <param name="fuelingRecordId">The fueling record identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>The attachment count.</returns>
    Task<int> CountForFuelingAsync(Guid fuelingRecordId, CancellationToken cancellationToken = default);

    /// <summary>Projects metadata for all attachments belonging to a maintenance record.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="maintenanceRecordId">The maintenance record identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A list of <see cref="AttachmentResponse"/> items.</returns>
    Task<List<AttachmentResponse>> GetForMaintenanceAsync(
        Guid vehicleId,
        Guid maintenanceRecordId,
        CancellationToken cancellationToken = default);

    /// <summary>Projects metadata for all attachments belonging to a fueling record.</summary>
    /// <param name="vehicleId">The owning vehicle identifier.</param>
    /// <param name="fuelingRecordId">The fueling record identifier.</param>
    /// <param name="cancellationToken">A token to observe cancellation requests.</param>
    /// <returns>A list of <see cref="AttachmentResponse"/> items.</returns>
    Task<List<AttachmentResponse>> GetForFuelingAsync(
        Guid vehicleId,
        Guid fuelingRecordId,
        CancellationToken cancellationToken = default);

    /// <summary>Marks a new attachment metadata record for insertion.</summary>
    /// <param name="attachment">The attachment entity to add.</param>
    void Add(Attachment attachment);

    /// <summary>Marks an attachment metadata record for deletion.</summary>
    /// <param name="attachment">The attachment entity to remove.</param>
    void Remove(Attachment attachment);
}
