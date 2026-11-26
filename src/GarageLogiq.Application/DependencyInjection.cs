using System.Reflection;
using FluentValidation;
using GarageLogiq.Application.Abstractions.Behaviors;
using GarageLogiq.Application.Abstractions.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace GarageLogiq.Application;

/// <summary>
/// Provides dependency injection registration methods for the Application layer,
/// including automatic discovery of CQRS handlers, FluentValidation validators, and pipeline decorators.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers Application layer services, validators, domain event handlers, and decorated CQRS handlers.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.AddApplicationFromAssembly(typeof(DependencyInjection).Assembly);
    }

    /// <summary>
    /// Registers validators, domain event handlers, and decorated CQRS handlers discovered in the specified assembly.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="assembly">The assembly to scan for handlers and validators.</param>
    /// <returns>The configured <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection AddApplicationFromAssembly(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        Type[] concreteTypes = assembly
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
                        && t.DeclaringType != typeof(ValidationDecorator)
                        && t.DeclaringType != typeof(LoggingDecorator))
            .ToArray();

        foreach (Type implementationType in concreteTypes)
        {
            foreach (Type serviceInterface in implementationType.GetInterfaces().Where(i => i.IsGenericType))
            {
                Type genericDefinition = serviceInterface.GetGenericTypeDefinition();

                if (genericDefinition == typeof(IDomainEventHandler<>))
                {
                    services.AddScoped(serviceInterface, implementationType);
                }
                else if (genericDefinition == typeof(ICommandHandler<>))
                {
                    RegisterDecoratedHandler(
                        services,
                        serviceInterface,
                        implementationType,
                        typeof(ValidationDecorator.CommandBaseHandler<>),
                        typeof(LoggingDecorator.CommandBaseHandler<>));
                }
                else if (genericDefinition == typeof(ICommandHandler<,>))
                {
                    RegisterDecoratedHandler(
                        services,
                        serviceInterface,
                        implementationType,
                        typeof(ValidationDecorator.CommandHandler<,>),
                        typeof(LoggingDecorator.CommandHandler<,>));
                }
                else if (genericDefinition == typeof(IQueryHandler<,>))
                {
                    RegisterDecoratedHandler(
                        services,
                        serviceInterface,
                        implementationType,
                        typeof(ValidationDecorator.QueryHandler<,>),
                        typeof(LoggingDecorator.QueryHandler<,>));
                }
            }
        }

        return services;
    }

    private static void RegisterDecoratedHandler(
        IServiceCollection services,
        Type serviceInterface,
        Type implementationType,
        Type validationDecoratorOpenType,
        Type loggingDecoratorOpenType)
    {
        Type[] typeArguments = serviceInterface.GetGenericArguments();
        Type closedValidationDecorator = validationDecoratorOpenType.MakeGenericType(typeArguments);
        Type closedLoggingDecorator = loggingDecoratorOpenType.MakeGenericType(typeArguments);

        services.AddScoped(implementationType);
        services.AddScoped(serviceInterface, sp =>
        {
            object inner = sp.GetRequiredService(implementationType);
            object validated = ActivatorUtilities.CreateInstance(sp, closedValidationDecorator, inner);
            return ActivatorUtilities.CreateInstance(sp, closedLoggingDecorator, validated);
        });
    }
}
