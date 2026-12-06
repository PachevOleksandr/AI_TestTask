namespace ClaimsModule.Application.Abstractions;

public sealed record IdempotencyRequest(string Key, string ScopeHash, string RequestHash);

public interface IRequestIdempotencyContext
{
    IdempotencyRequest? Request { get; }
}

public interface IIdempotencyStore
{
    Task<TResponse> ExecuteAsync<TResponse>(
        IdempotencyRequest request,
        Func<CancellationToken, Task<TResponse>> operation,
        CancellationToken cancellationToken);
}

public sealed class IdempotencyConflictException()
    : Exception("This Idempotency-Key has already been used with a different request.");
