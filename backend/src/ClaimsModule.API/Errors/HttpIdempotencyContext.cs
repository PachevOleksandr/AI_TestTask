using ClaimsModule.Application.Abstractions;

namespace ClaimsModule.API.Errors;

public sealed class HttpIdempotencyContext : IRequestIdempotencyContext
{
    public IdempotencyRequest? Request { get; private set; }

    internal void Set(IdempotencyRequest request) => Request = request;
}
