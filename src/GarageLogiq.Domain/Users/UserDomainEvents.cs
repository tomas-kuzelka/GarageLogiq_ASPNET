using GarageLogiq.Domain.Abstractions;

namespace GarageLogiq.Domain.Users;

/// <summary>
/// Domain event raised when a new user account has been registered.
/// </summary>
/// <param name="UserId">The identifier of the newly registered user.</param>
/// <param name="Email">The normalized email address of the user.</param>
/// <param name="OccurredOnUtc">The UTC timestamp when registration occurred.</param>
public sealed record UserRegisteredDomainEvent(
    Guid UserId,
    string Email,
    DateTimeOffset OccurredOnUtc) : DomainEventBase(OccurredOnUtc);
