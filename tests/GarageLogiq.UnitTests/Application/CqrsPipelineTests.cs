using FluentValidation;
using GarageLogiq.Application;
using GarageLogiq.Application.Abstractions.Messaging;
using GarageLogiq.Application.Common.Pagination;
using GarageLogiq.Domain.Abstractions;
using GarageLogiq.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Xunit;

namespace GarageLogiq.UnitTests.Application;

public sealed class CqrsPipelineTests
{
    [Fact]
    public async Task CommandPipeline_WhenValid_ShouldExecuteInnerHandlerAndReturnValue()
    {
        await using ServiceProvider provider = BuildTestServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        ICommandHandler<TestCreateItemCommand, string> handler =
            scope.ServiceProvider.GetRequiredService<ICommandHandler<TestCreateItemCommand, string>>();

        Result<string> result = await handler.HandleAsync(new TestCreateItemCommand("Oil Filter", 350m));

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe("Created:Oil Filter:350");
    }

    [Fact]
    public async Task CommandPipeline_WhenValidationFails_ShouldShortCircuitAndReturnValidationError()
    {
        await using ServiceProvider provider = BuildTestServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        var state = scope.ServiceProvider.GetRequiredService<ExecutionTracker>();
        ICommandHandler<TestCreateItemCommand, string> handler =
            scope.ServiceProvider.GetRequiredService<ICommandHandler<TestCreateItemCommand, string>>();

        Result<string> result = await handler.HandleAsync(new TestCreateItemCommand(string.Empty, -10m));

        result.IsFailure.ShouldBeTrue();
        state.HandlerExecuted.ShouldBeFalse();

        ValidationError validationError = result.Error.ShouldBeOfType<ValidationError>();
        validationError.Errors.Count.ShouldBe(2);
        validationError.Errors.ShouldContain(e => e.Code == nameof(TestCreateItemCommand.Name));
        validationError.Errors.ShouldContain(e => e.Code == nameof(TestCreateItemCommand.Price));
    }

    [Fact]
    public async Task QueryPipeline_WhenPageInvalid_ShouldReturnValidationError()
    {
        await using ServiceProvider provider = BuildTestServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        IQueryHandler<TestGetPageQuery, PagedList<string>> handler =
            scope.ServiceProvider.GetRequiredService<IQueryHandler<TestGetPageQuery, PagedList<string>>>();

        Result<PagedList<string>> result = await handler.HandleAsync(new TestGetPageQuery(0, 20));

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBeOfType<ValidationError>();
    }

    [Fact]
    public void PagedList_ShouldComputeTotalPagesAndNavigationFlagsCorrectly()
    {
        var page1 = new PagedList<int>([1, 2, 3], Page: 1, PageSize: 3, TotalCount: 7);
        var page3 = new PagedList<int>([7], Page: 3, PageSize: 3, TotalCount: 7);

        page1.TotalPages.ShouldBe(3);
        page1.HasPreviousPage.ShouldBeFalse();
        page1.HasNextPage.ShouldBeTrue();

        page3.HasPreviousPage.ShouldBeTrue();
        page3.HasNextPage.ShouldBeFalse();
    }

    [Fact]
    public async Task DomainEventDispatcher_ShouldInvokeAllRegisteredHandlersForEventType()
    {
        var services = new ServiceCollection();
        services.AddSingleton<List<string>>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddApplicationFromAssembly(typeof(CqrsPipelineTests).Assembly);

        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        IDomainEventDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IDomainEventDispatcher>();
        List<string> log = scope.ServiceProvider.GetRequiredService<List<string>>();

        await dispatcher.DispatchAsync([new TestItemCreatedDomainEvent("Spark Plug", DateTimeOffset.UtcNow)]);

        log.ShouldBe(["First:Spark Plug", "Second:Spark Plug"]);
    }

    private static ServiceProvider BuildTestServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Debug));
        services.AddScoped<ExecutionTracker>();
        services.AddApplicationFromAssembly(typeof(CqrsPipelineTests).Assembly);
        return services.BuildServiceProvider();
    }

    private sealed class ExecutionTracker
    {
        public bool HandlerExecuted { get; set; }
    }

    private sealed record TestCreateItemCommand(string Name, decimal Price) : ICommand<string>;

    private sealed class TestCreateItemValidator : AbstractValidator<TestCreateItemCommand>
    {
        public TestCreateItemValidator()
        {
            RuleFor(x => x.Name).NotEmpty();
            RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        }
    }

    private sealed class TestCreateItemCommandHandler(ExecutionTracker tracker)
        : ICommandHandler<TestCreateItemCommand, string>
    {
        public Task<Result<string>> HandleAsync(TestCreateItemCommand command, CancellationToken cancellationToken = default)
        {
            tracker.HandlerExecuted = true;
            return Task.FromResult(Result.Success($"Created:{command.Name}:{command.Price}"));
        }
    }

    private sealed record TestGetPageQuery(int Page, int PageSize) : IQuery<PagedList<string>>;

    private sealed class TestGetPageValidator : AbstractValidator<TestGetPageQuery>
    {
        public TestGetPageValidator()
        {
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        }
    }

    private sealed class TestGetPageQueryHandler : IQueryHandler<TestGetPageQuery, PagedList<string>>
    {
        public Task<Result<PagedList<string>>> HandleAsync(TestGetPageQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new PagedList<string>(["A"], query.Page, query.PageSize, 1)));
    }

    private sealed record TestItemCreatedDomainEvent(string ItemName, DateTimeOffset OccurredOnUtc)
        : DomainEventBase(OccurredOnUtc);

    private sealed class FirstTestItemCreatedHandler(List<string> log) : IDomainEventHandler<TestItemCreatedDomainEvent>
    {
        public Task HandleAsync(TestItemCreatedDomainEvent domainEvent, CancellationToken cancellationToken = default)
        {
            log.Add($"First:{domainEvent.ItemName}");
            return Task.CompletedTask;
        }
    }

    private sealed class SecondTestItemCreatedHandler(List<string> log) : IDomainEventHandler<TestItemCreatedDomainEvent>
    {
        public Task HandleAsync(TestItemCreatedDomainEvent domainEvent, CancellationToken cancellationToken = default)
        {
            log.Add($"Second:{domainEvent.ItemName}");
            return Task.CompletedTask;
        }
    }
}
