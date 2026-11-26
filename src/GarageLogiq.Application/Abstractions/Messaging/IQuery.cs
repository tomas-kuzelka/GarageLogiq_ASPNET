using System.Diagnostics.CodeAnalysis;

namespace GarageLogiq.Application.Abstractions.Messaging;

/// <summary>
/// Marker interface representing a side-effect-free read query that returns a response of type <typeparamref name="TResponse"/>.
/// </summary>
/// <typeparam name="TResponse">The read-model response type.</typeparam>
[SuppressMessage("Design", "CA1040:Avoid empty interfaces", Justification = "CQRS marker interface for compile-time query constraints.")]
public interface IQuery<TResponse>;
