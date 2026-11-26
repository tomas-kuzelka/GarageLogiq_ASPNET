using System.Reflection;
using GarageLogiq.Domain.Abstractions;
using NetArchTest.Rules;
using Shouldly;
using Xunit;
using ArchResult = NetArchTest.Rules.TestResult;

namespace GarageLogiq.ArchitectureTests;

public sealed class DomainConventionTests
{
    private static readonly Assembly DomainAssembly = typeof(Entity<>).Assembly;

    [Fact]
    public void DomainEvents_ShouldBeSealedAndEndWithDomainEvent()
    {
        ArchResult result = Types.InAssembly(DomainAssembly)
            .That()
            .ImplementInterface(typeof(IDomainEvent))
            .And()
            .AreNotAbstract()
            .Should()
            .BeSealed()
            .And()
            .HaveNameEndingWith("DomainEvent", StringComparison.Ordinal)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void ConcreteDomainEntities_ShouldBeSealed_AndHaveNoPublicConstructors()
    {
        IEnumerable<Type> entityTypes = DomainAssembly
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && InheritsFromGenericEntity(t));

        foreach (Type entityType in entityTypes)
        {
            entityType.IsSealed.ShouldBeTrue($"{entityType.Name} must be sealed.");

            ConstructorInfo[] publicConstructors = entityType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
            publicConstructors.ShouldBeEmpty($"{entityType.Name} must use static factory methods instead of public constructors.");
        }
    }

    private static bool InheritsFromGenericEntity(Type type)
    {
        Type? current = type.BaseType;
        while (current is not null)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(Entity<>))
            {
                return true;
            }

            current = current.BaseType;
        }

        return false;
    }
}
