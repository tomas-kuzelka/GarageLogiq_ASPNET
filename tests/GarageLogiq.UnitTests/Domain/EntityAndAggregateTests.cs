using GarageLogiq.Domain.Abstractions;
using Shouldly;
using Xunit;

namespace GarageLogiq.UnitTests.Domain;

public sealed class EntityAndAggregateTests
{
    [Fact]
    public void Entities_WithSameTypeAndId_ShouldBeEqual()
    {
        var id = Guid.CreateVersion7();
        var left = new SampleAggregate(id);
        var right = new SampleAggregate(id);

        (left == right).ShouldBeTrue();
        left.Equals(right).ShouldBeTrue();
        left.GetHashCode().ShouldBe(right.GetHashCode());
    }

    [Fact]
    public void Entities_WithSameIdButDifferentRuntimeTypes_ShouldNotBeEqual()
    {
        var id = Guid.CreateVersion7();
        Entity<Guid> left = new SampleAggregate(id);
        Entity<Guid> right = new OtherEntity(id);

        (left == right).ShouldBeFalse();
        left.Equals(right).ShouldBeFalse();
    }

    [Fact]
    public void Entity_WithEmptyGuid_ShouldThrowArgumentException()
    {
        Should.Throw<ArgumentException>(() => new SampleAggregate(Guid.Empty));
    }

    [Fact]
    public void AggregateRoot_ShouldCollectAndClearDomainEvents()
    {
        var aggregate = new SampleAggregate(Guid.CreateVersion7());
        DateTimeOffset now = DateTimeOffset.UtcNow;

        aggregate.TriggerSampleEvent(now);

        aggregate.DomainEvents.Count.ShouldBe(1);
        aggregate.DomainEvents.Single().ShouldBeOfType<SampleTriggeredDomainEvent>()
            .OccurredOnUtc.ShouldBe(now);

        aggregate.ClearDomainEvents();
        aggregate.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void AggregateRoot_ExplicitAuditableInterface_ShouldSetTimestamps()
    {
        var aggregate = new SampleAggregate(Guid.CreateVersion7());
        IAuditableEntity auditable = aggregate;
        DateTimeOffset created = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset updated = created.AddHours(2);

        auditable.SetCreated(created);
        auditable.SetUpdated(updated);

        aggregate.CreatedAtUtc.ShouldBe(created);
        aggregate.UpdatedAtUtc.ShouldBe(updated);
    }

    private sealed record SampleTriggeredDomainEvent(DateTimeOffset OccurredOnUtc)
        : DomainEventBase(OccurredOnUtc);

    private sealed class SampleAggregate(Guid id) : AggregateRoot<Guid>(id)
    {
        public void TriggerSampleEvent(DateTimeOffset occurredOnUtc) =>
            RaiseDomainEvent(new SampleTriggeredDomainEvent(occurredOnUtc));
    }

    private sealed class OtherEntity(Guid id) : Entity<Guid>(id);
}
