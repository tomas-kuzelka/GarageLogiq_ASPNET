using System.Reflection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GarageLogiq.Api.Endpoints;

/// <summary>
/// Provides extension methods for automatic discovery, registration, and mapping of <see cref="IEndpointGroup"/> modules.
/// </summary>
public static class EndpointExtensions
{
    /// <summary>
    /// Discovers and registers all <see cref="IEndpointGroup"/> implementations in the specified assembly.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="assembly">The assembly containing endpoint group definitions.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection AddEndpointGroups(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        ServiceDescriptor[] descriptors = assembly
            .DefinedTypes
            .Where(type => type is { IsAbstract: false, IsInterface: false }
                           && type.IsAssignableTo(typeof(IEndpointGroup)))
            .Select(type => ServiceDescriptor.Transient(typeof(IEndpointGroup), type))
            .ToArray();

        services.TryAddEnumerable(descriptors);

        return services;
    }

    /// <summary>
    /// Maps all registered <see cref="IEndpointGroup"/> modules under the <c>/api/v1</c> route prefix.
    /// </summary>
    /// <param name="app">The web application instance.</param>
    /// <returns>The configured <see cref="IApplicationBuilder"/>.</returns>
    public static IApplicationBuilder MapEndpointGroups(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        RouteGroupBuilder versionedGroup = app.MapGroup("/api/v1");

        IEnumerable<IEndpointGroup> endpointGroups = app.Services.GetRequiredService<IEnumerable<IEndpointGroup>>();
        foreach (IEndpointGroup endpointGroup in endpointGroups)
        {
            endpointGroup.MapEndpoints(versionedGroup);
        }

        return app;
    }
}
