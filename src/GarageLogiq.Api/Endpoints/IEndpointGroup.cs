namespace GarageLogiq.Api.Endpoints;

/// <summary>
/// Defines a cohesive group of Minimal API endpoints belonging to a single feature or resource module.
/// </summary>
public interface IEndpointGroup
{
    /// <summary>
    /// Maps the module's HTTP endpoints onto the provided versioned route builder.
    /// </summary>
    /// <param name="app">The route builder scoped to the API version prefix (e.g. <c>/api/v1</c>).</param>
    void MapEndpoints(IEndpointRouteBuilder app);
}
