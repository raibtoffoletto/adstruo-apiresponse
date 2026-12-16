using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Adstruo.ApiResponse;

/// <summary>Writes every unhandled exception as an <see cref="ApiResult"/></summary>
internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        ApiException error = exception switch
        {
            ApiException ex => ex,
            BadHttpRequestException { StatusCode: 400 } => new FailedToParseRequestException(),
            BadHttpRequestException ex => new ApiException(
                ex.StatusCode,
                ApiExceptionError.ForStatusCode(ex.StatusCode).Error
            ),
            _ => new UnknownException(),
        };

        if (exception is ApiException or BadHttpRequestException)
        {
            logger.LogDebug(exception, "[{Error}] {Message}", error.Error, error.Message);
        }
        else
        {
            logger.LogError(exception, "Unhandled exception");
        }

        await ApiResult.FromException(error).ExecuteAsync(httpContext);

        return true;
    }
}
