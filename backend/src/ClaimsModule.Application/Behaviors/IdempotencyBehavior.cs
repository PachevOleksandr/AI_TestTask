using ClaimsModule.Application.Abstractions;
using MediatR;

namespace ClaimsModule.Application.Behaviors;

public sealed class IdempotencyBehavior<TRequest, TResponse>(
    IRequestIdempotencyContext requestContext,
    IIdempotencyStore idempotencyStore) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var idempotencyRequest = requestContext.Request;
        if (idempotencyRequest is null)
        {
            return next();
        }

        return idempotencyStore.ExecuteAsync(
            idempotencyRequest,
            _ => next(),
            cancellationToken);
    }
}
