using ClaimsModule.Application.Abstractions;

namespace ClaimsModule.API.Errors;

public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-ID";
    internal static readonly object ItemKey = new();

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = TryReadCorrelationId(context.Request.Headers[HeaderName]) ?? Guid.NewGuid();
        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId.ToString("D");
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["TraceId"] = context.TraceIdentifier
        }))
        {
            await next(context);
        }
    }

    private static Guid? TryReadCorrelationId(Microsoft.Extensions.Primitives.StringValues values)
    {
        if (values.Count != 1 || !Guid.TryParse(values[0], out var correlationId) || correlationId == Guid.Empty)
        {
            return null;
        }

        return correlationId;
    }
}

public sealed class HttpCorrelationContext(IHttpContextAccessor accessor) : ICorrelationContext
{
    public Guid? CorrelationId => accessor.HttpContext?.Items[CorrelationIdMiddleware.ItemKey] is Guid correlationId
        ? correlationId
        : null;
}
