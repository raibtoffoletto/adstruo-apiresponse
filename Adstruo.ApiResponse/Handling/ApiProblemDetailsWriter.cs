using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Adstruo.ApiResponse;

/// <summary>
/// Writes the framework's problem details (status code pages, validation) as an
/// <see cref="ApiResult"/> instead of <c>application/problem+json</c>
/// </summary>
internal sealed class ApiProblemDetailsWriter : IProblemDetailsWriter
{
    public bool CanWrite(ProblemDetailsContext context) => true;

    public ValueTask WriteAsync(ProblemDetailsContext context)
    {
        ProblemDetails problem = context.ProblemDetails;
        int code = problem.Status ?? context.HttpContext.Response.StatusCode;

        ApiException error = problem is HttpValidationProblemDetails validation
            ? new ValidationFailedException(ToJsonNames(validation.Errors, context.HttpContext))
            : new ApiException(code, ApiExceptionError.ForStatusCode(code).Error, problem.Detail);

        return new ValueTask(ApiResult.FromException(error).ExecuteAsync(context.HttpContext));
    }

    /// <summary>
    /// Validation reports C# property names ("Items[1].Price"). Converts them with the app's JSON
    /// naming policy ("items[1].price"), so they match the names the client sent.
    /// </summary>
    private static IDictionary<string, string[]> ToJsonNames(
        IDictionary<string, string[]> errors,
        HttpContext httpContext
    )
    {
        JsonSerializerOptions options = httpContext
            .RequestServices?.GetService<IOptions<HttpJsonOptions>>()
            ?.Value.SerializerOptions
            ?? JsonSerializerOptions.Web;

        if (options.PropertyNamingPolicy is not JsonNamingPolicy policy)
        {
            return errors;
        }

        Dictionary<string, string[]> converted = new(errors.Count);

        foreach ((string key, string[] messages) in errors)
        {
            string name = string.Join(
                '.',
                key.Split('.').Select(part => ConvertPart(part, policy))
            );

            converted[name] = converted.TryGetValue(name, out string[]? existing)
                ? [.. existing, .. messages]
                : messages;
        }

        return converted;
    }

    /// <summary>Converts the name and keeps an index: "Items[1]" → "items[1]"</summary>
    private static string ConvertPart(string part, JsonNamingPolicy policy)
    {
        int index = part.IndexOf('[');

        return index < 0
            ? policy.ConvertName(part)
            : policy.ConvertName(part[..index]) + part[index..];
    }
}
