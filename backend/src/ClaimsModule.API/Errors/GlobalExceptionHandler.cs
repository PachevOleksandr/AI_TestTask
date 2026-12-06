using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.API.Errors;

public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        var (status, title, code) = exception switch
        {
            ValidationException => (StatusCodes.Status422UnprocessableEntity, "One or more validation errors occurred.", "VALIDATION_FAILED"),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "The resource changed while this request was being processed.", "CONCURRENCY_CONFLICT"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "The requested resource was not found.", "RESOURCE_NOT_FOUND"),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "The operation is not permitted.", "FORBIDDEN"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.", "INTERNAL_ERROR")
        };

        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled request exception. TraceId: {TraceId}", httpContext.TraceIdentifier);
        }
        else
        {
            logger.LogInformation(
                "Request failed with {StatusCode} and {ErrorCode}. TraceId: {TraceId}",
                status,
                code,
                httpContext.TraceIdentifier);
        }

        var problem = new ProblemDetails
        {
            Type = $"urn:claims-module:problem:{code.ToLowerInvariant()}",
            Title = title,
            Status = status,
            Instance = httpContext.Request.Path
        };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        if (exception is ValidationException validationException)
        {
            problem.Extensions["errors"] = validationException.Errors
                .GroupBy(failure => failure.PropertyName)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray());
        }

        httpContext.Response.StatusCode = status;
        await problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = status >= 500 ? exception : null
        });

        return true;
    }
}
