using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Vehicles;

/// <summary>
/// Domain event raised when a new vehicle is added to a user's garage.
/// </summary>
/// <param name="VehicleId">The identifier of the created vehicle.</param>
/// <param name="OwnerId">The identifier of the owning user.</param>
/// <param name="OccurredOnUtc">The UTC timestamp when creation occurred.</param>
public sealed record VehicleCreatedDomainEvent(
    Guid VehicleId,
    Guid OwnerId,
    DateTimeOffset OccurredOnUtc) : DomainEventBase(OccurredOnUtc);

/// <summary>
/// Domain event raised when a vehicle is permanently deleted so dependent infrastructure
/// (such as physical attachment storage) can clean up associated files after transaction commit.
/// </summary>
/// <param name="VehicleId">The identifier of the deleted vehicle.</param>
/// <param name="OwnerId">The identifier of the owning user.</param>
/// <param name="OccurredOnUtc">The UTC timestamp when deletion occurred.</param>
public sealed record VehicleDeletedDomainEvent(
    Guid VehicleId,
    Guid OwnerId,
    DateTimeOffset OccurredOnUtc) : DomainEventBase(OccurredOnUtc);
