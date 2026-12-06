using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Behaviors;
using Xunit;

namespace ClaimsModule.Tests.Application;

public sealed class IdempotencyBehaviorTests
{
    [Fact]
    public async Task Keyed_request_runs_through_store_and_executes_handler_once()
    {
        var idempotencyRequest = new IdempotencyRequest("key", "scope", "payload");
        var store = new RecordingIdempotencyStore();
        var behavior = new IdempotencyBehavior<TestCommand, string>(
            new TestRequestContext(idempotencyRequest), store);
        var handlerCalls = 0;

        var response = await behavior.Handle(new TestCommand(), () =>
        {
            handlerCalls++;
            return Task.FromResult("response");
        }, TestContext.Current.CancellationToken);

        Assert.Equal("response", response);
        Assert.Equal(1, handlerCalls);
        Assert.Equal(idempotencyRequest, store.ReceivedRequest);
    }

    [Fact]
    public async Task Request_without_key_bypasses_store()
    {
        var store = new RecordingIdempotencyStore();
        var behavior = new IdempotencyBehavior<TestCommand, string>(new TestRequestContext(null), store);

        var response = await behavior.Handle(
            new TestCommand(),
            () => Task.FromResult("response"),
            TestContext.Current.CancellationToken);

        Assert.Equal("response", response);
        Assert.Null(store.ReceivedRequest);
    }

    private sealed record TestCommand;

    private sealed class TestRequestContext(IdempotencyRequest? request) : IRequestIdempotencyContext
    {
        public IdempotencyRequest? Request { get; } = request;
    }

    private sealed class RecordingIdempotencyStore : IIdempotencyStore
    {
        public IdempotencyRequest? ReceivedRequest { get; private set; }

        public async Task<TResponse> ExecuteAsync<TResponse>(
            IdempotencyRequest request,
            Func<CancellationToken, Task<TResponse>> operation,
            CancellationToken cancellationToken)
        {
            ReceivedRequest = request;
            return await operation(cancellationToken);
        }
    }
}
