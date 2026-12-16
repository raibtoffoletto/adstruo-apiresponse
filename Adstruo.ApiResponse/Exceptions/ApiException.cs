namespace Adstruo.ApiResponse;

/// <summary>Exception with an HTTP status code and an error key, written to the client as an <see cref="ApiResult"/></summary>
/// <param name="code">HTTP status code</param>
/// <param name="error">Error key (UPPER_SNAKE)</param>
/// <param name="message">Description for the client; defaults to the description of the status code</param>
/// <param name="details">Validation errors: field → messages</param>
public class ApiException(
    int code,
    string error,
    string? message = null,
    IDictionary<string, string[]>? details = null
) : Exception(message ?? ApiExceptionError.ForStatusCode(code).Description)
{
    /// <summary>HTTP status code</summary>
    public int Code { get; } = code;

    /// <summary>Error key</summary>
    public string Error { get; } = error;

    /// <summary>Validation errors: field → messages</summary>
    public IDictionary<string, string[]>? Details { get; } = details;
}
