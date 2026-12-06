using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ClaimsModule.API.Errors;

public static class ApiProblemDetailsFactory
{
    public static ProblemDetails Create(
        HttpContext context,
        int status,
        string title,
        string code,
        IDictionary<string, string[]>? errors = null)
    {
        var problem = new ProblemDetails
        {
            Type = GetTypeUri(code),
            Title = title,
            Status = status,
            Instance = context.Request.Path
        };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        if (context.Items[CorrelationIdMiddleware.ItemKey] is Guid correlationId)
        {
            problem.Extensions["correlationId"] = correlationId;
        }

        if (errors is not null)
        {
            problem.Extensions["errors"] = errors;
        }

        return problem;
    }

    public static IActionResult CreateModelStateResponse(ActionContext context)
    {
        var modelErrors = context.ModelState
            .Where(item => item.Value?.Errors.Count > 0)
            .SelectMany(item => item.Value!.Errors.Select(error =>
                (Field: NormalizeFieldName(item.Key), Message: string.IsNullOrWhiteSpace(error.ErrorMessage)
                    ? "The supplied value is invalid."
                    : error.ErrorMessage)))
            .GroupBy(item => item.Field, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Select(item => item.Message).Distinct().ToArray());

        var isMalformedRequest = context.ModelState.Any(item =>
            item.Value?.Errors.Any(error => error.Exception is not null) == true ||
            item.Key == "$" || item.Key.StartsWith("$.", StringComparison.Ordinal));
        if (!isMalformedRequest)
        {
            var bodyParameterNames = context.ActionDescriptor.Parameters
                .Where(parameter => parameter.BindingInfo?.BindingSource == Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Body)
                .Select(parameter => parameter.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            isMalformedRequest = context.ModelState.Any(item =>
                bodyParameterNames.Contains(item.Key) &&
                item.Value?.Errors.Any(error => error.ErrorMessage.EndsWith("field is required.", StringComparison.OrdinalIgnoreCase)) == true);
        }
        var status = isMalformedRequest ? StatusCodes.Status400BadRequest : StatusCodes.Status422UnprocessableEntity;
        var code = isMalformedRequest ? "BAD_REQUEST" : "VALIDATION_FAILED";
        var title = isMalformedRequest
            ? "The request could not be understood."
            : "One or more validation errors occurred.";

        return new ObjectResult(Create(context.HttpContext, status, title, code, modelErrors))
        {
            StatusCode = status
        };
    }

    public static string NormalizeFieldName(string fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName) || fieldName == "$")
        {
            return "request";
        }

        var path = fieldName.StartsWith("$.", StringComparison.Ordinal) ? fieldName[2..] : fieldName;
        return string.Join('.', path.Split('.').Select(segment =>
        {
            var arrayStart = segment.IndexOf('[');
            var property = arrayStart < 0 ? segment : segment[..arrayStart];
            var suffix = arrayStart < 0 ? string.Empty : segment[arrayStart..];
            return JsonNamingPolicy.CamelCase.ConvertName(property) + suffix;
        }));
    }

    private static string GetTypeUri(string code) => code switch
    {
        "VALIDATION_FAILED" => "urn:claims-module:problem:validation",
        "BAD_REQUEST" => "urn:claims-module:problem:bad-request",
        "CONCURRENCY_CONFLICT" or "IDEMPOTENCY_CONFLICT" => "urn:claims-module:problem:conflict",
        "RESOURCE_NOT_FOUND" => "urn:claims-module:problem:not-found",
        "FORBIDDEN" => "urn:claims-module:problem:forbidden",
        _ => "urn:claims-module:problem:internal-error"
    };
}
