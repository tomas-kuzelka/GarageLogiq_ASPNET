using System.Reflection;
using FluentValidation;
using GarageLogiq.Api.Endpoints;
using GarageLogiq.Application.Abstractions.Behaviors;
using GarageLogiq.Application.Abstractions.Messaging;
using NetArchTest.Rules;
using Shouldly;
using Xunit;
using ArchResult = NetArchTest.Rules.TestResult;

namespace GarageLogiq.ArchitectureTests;

public sealed class ApplicationAndApiConventionTests
{
    private static readonly Assembly ApplicationAssembly = typeof(Application.DependencyInjection).Assembly;
    private static readonly Assembly ApiAssembly = typeof(Program).Assembly;

    [Fact]
    public void CommandHandlers_ShouldBeSealed_AndEndWithCommandHandler()
    {
        Type[] handlerTypes = ApplicationAssembly
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false }
                        && t.DeclaringType != typeof(ValidationDecorator)
                        && t.DeclaringType != typeof(LoggingDecorator)
                        && t.GetInterfaces().Any(i =>
                            i.IsGenericType &&
                            (i.GetGenericTypeDefinition() == typeof(ICommandHandler<>) ||
                             i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>))))
            .ToArray();

        foreach (Type handlerType in handlerTypes)
        {
            handlerType.IsSealed.ShouldBeTrue($"{handlerType.Name} must be sealed.");
            handlerType.Name.ShouldEndWith("CommandHandler");
        }
    }

    [Fact]
    public void QueryHandlers_ShouldBeSealed_AndEndWithQueryHandler()
    {
        Type[] handlerTypes = ApplicationAssembly
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false }
                        && t.DeclaringType != typeof(ValidationDecorator)
                        && t.DeclaringType != typeof(LoggingDecorator)
                        && t.GetInterfaces().Any(i =>
                            i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)))
            .ToArray();

        foreach (Type handlerType in handlerTypes)
        {
            handlerType.IsSealed.ShouldBeTrue($"{handlerType.Name} must be sealed.");
            handlerType.Name.ShouldEndWith("QueryHandler");
        }
    }

    [Fact]
    public void Validators_ShouldBeSealed_AndEndWithValidator()
    {
        ArchResult result = Types.InAssembly(ApplicationAssembly)
            .That()
            .Inherit(typeof(AbstractValidator<>))
            .And()
            .AreNotAbstract()
            .Should()
            .BeSealed()
            .And()
            .HaveNameEndingWith("Validator", StringComparison.Ordinal)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void EndpointGroups_ShouldBeSealed_AndEndWithEndpoints()
    {
        ArchResult result = Types.InAssembly(ApiAssembly)
            .That()
            .ImplementInterface(typeof(IEndpointGroup))
            .And()
            .AreNotAbstract()
            .Should()
            .BeSealed()
            .And()
            .HaveNameEndingWith("Endpoints", StringComparison.Ordinal)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue();
    }
}
