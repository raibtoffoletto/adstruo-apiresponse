namespace Adstruo.ApiResponse;

/// <summary>Collection of built-in error keys</summary>
public static class ApiExceptionError
{
    /// <summary>ALL_FIELDS_REQUIRED</summary>
    public const string ALL_FIELDS_REQUIRED = "ALL_FIELDS_REQUIRED";

    /// <summary>BAD_REQUEST</summary>
    public const string BAD_REQUEST = "BAD_REQUEST";

    /// <summary>CONFLICT</summary>
    public const string CONFLICT = "CONFLICT";

    /// <summary>FAILED_TO_PARSE_REQUEST</summary>
    public const string FAILED_TO_PARSE_REQUEST = "FAILED_TO_PARSE_REQUEST";

    /// <summary>FORBIDDEN</summary>
    public const string FORBIDDEN = "FORBIDDEN";

    /// <summary>INVALID_USER_CREDENTIALS</summary>
    public const string INVALID_USER_CREDENTIALS = "INVALID_USER_CREDENTIALS";

    /// <summary>METHOD_NOT_ALLOWED</summary>
    public const string METHOD_NOT_ALLOWED = "METHOD_NOT_ALLOWED";

    /// <summary>NETWORK_ERROR</summary>
    public const string NETWORK_ERROR = "NETWORK_ERROR";

    /// <summary>NOT_FOUND</summary>
    public const string NOT_FOUND = "NOT_FOUND";

    /// <summary>PAYLOAD_TOO_LARGE</summary>
    public const string PAYLOAD_TOO_LARGE = "PAYLOAD_TOO_LARGE";

    /// <summary>TOO_MANY_REQUESTS</summary>
    public const string TOO_MANY_REQUESTS = "TOO_MANY_REQUESTS";

    /// <summary>UNAUTHENTICATED</summary>
    public const string UNAUTHENTICATED = "UNAUTHENTICATED";

    /// <summary>UNAUTHORIZED</summary>
    public const string UNAUTHORIZED = "UNAUTHORIZED";

    /// <summary>UNKNOWN</summary>
    public const string UNKNOWN = "UNKNOWN";

    /// <summary>UNSUPPORTED_MEDIA_TYPE</summary>
    public const string UNSUPPORTED_MEDIA_TYPE = "UNSUPPORTED_MEDIA_TYPE";

    /// <summary>VALIDATION_FAILED</summary>
    public const string VALIDATION_FAILED = "VALIDATION_FAILED";

    /// <summary>Maps an HTTP status code to its default error key and description</summary>
    internal static (string Error, string Description) ForStatusCode(int statusCode) =>
        statusCode switch
        {
            400 => (BAD_REQUEST, BadRequestException.Description),
            401 => (UNAUTHENTICATED, UnauthenticatedException.Description),
            403 => (FORBIDDEN, ForbiddenException.Description),
            404 => (NOT_FOUND, NotFoundException.Description),
            405 => (METHOD_NOT_ALLOWED, MethodNotAllowedDescription),
            409 => (CONFLICT, ConflictException.Description),
            413 => (PAYLOAD_TOO_LARGE, PayloadTooLargeException.Description),
            415 => (UNSUPPORTED_MEDIA_TYPE, UnsupportedMediaTypeException.Description),
            422 => (VALIDATION_FAILED, ValidationFailedException.Description),
            429 => (TOO_MANY_REQUESTS, TooManyRequestsException.Description),
            503 => (NETWORK_ERROR, NetworkErrorException.Description),
            < 500 => (BAD_REQUEST, BadRequestException.Description),
            _ => (UNKNOWN, UnknownException.Description),
        };

    private const string MethodNotAllowedDescription =
        "This method is not allowed for the requested resource";
}
