using System.Security.Cryptography;
using System.Text;
using ClaimsModule.Application.Abstractions;
using Microsoft.AspNetCore.WebUtilities;

namespace ClaimsModule.API.Errors;

public sealed class IdempotencyRequestMiddleware(RequestDelegate next)
{
    public const string HeaderName = "Idempotency-Key";
    private const int MaximumKeyLength = 255;

    public async Task InvokeAsync(HttpContext context, HttpIdempotencyContext idempotencyContext)
    {
        if (!IsWriteMethod(context.Request.Method) || !context.Request.Headers.TryGetValue(HeaderName, out var values))
        {
            await next(context);
            return;
        }

        if (values.Count != 1 || string.IsNullOrWhiteSpace(values[0]) || values[0]!.Length > MaximumKeyLength)
        {
            await WriteInvalidKeyResponseAsync(context);
            return;
        }

        var scope = $"{context.Request.Method}\n{context.Request.PathBase}{context.Request.Path}{context.Request.QueryString}";
        var scopeHash = Hash(Encoding.UTF8.GetBytes(scope));
        var requestHash = await HashRequestAsync(context.Request, context.RequestAborted);
        idempotencyContext.Set(new IdempotencyRequest(values[0]!.Trim(), scopeHash, requestHash));
        await next(context);
    }

    private static bool IsWriteMethod(string method) =>
        HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);

    private static async Task<string> HashRequestAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        request.EnableBuffering();
        var initialPosition = request.Body.Position;
        request.Body.Position = 0;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(request.ContentType ?? string.Empty));
        var buffer = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            hash.AppendData(buffer.AsSpan(0, read));
        }

        request.Body.Position = initialPosition;
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static string Hash(byte[] value) => Convert.ToHexString(SHA256.HashData(value));

    private static async Task WriteInvalidKeyResponseAsync(HttpContext context)
    {
        var problemDetailsService = context.RequestServices.GetRequiredService<IProblemDetailsService>();
        var problem = ApiProblemDetailsFactory.Create(
            context,
            StatusCodes.Status400BadRequest,
            "The Idempotency-Key header is invalid.",
            "BAD_REQUEST",
            new Dictionary<string, string[]>
            {
                ["Idempotency-Key"] = [$"Supply exactly one non-empty key of at most {MaximumKeyLength} characters."]
            });
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem
        });
    }
}
