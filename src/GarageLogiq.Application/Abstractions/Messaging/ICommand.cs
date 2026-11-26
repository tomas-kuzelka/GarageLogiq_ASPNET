using System.Diagnostics.CodeAnalysis;

namespace GarageLogiq.Application.Abstractions.Messaging;

/// <summary>
/// Marker interface representing a state-mutating command that does not return a payload value.
/// </summary>
[SuppressMessage("Design", "CA1040:Avoid empty interfaces", Justification = "CQRS marker interface for compile-time command constraints.")]
public interface ICommand;

/// <summary>
/// Marker interface representing a state-mutating command that returns a response of type <typeparamref name="TResponse"/>.
/// </summary>
/// <typeparam name="TResponse">The type of value returned when the command succeeds.</typeparam>
[SuppressMessage("Design", "CA1040:Avoid empty interfaces", Justification = "CQRS marker interface for compile-time command constraints.")]
public interface ICommand<TResponse>;
