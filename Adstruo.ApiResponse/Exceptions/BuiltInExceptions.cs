namespace Adstruo.ApiResponse;

/// <summary>400 ALL_FIELDS_REQUIRED</summary>
public class AllFieldsRequiredException(string? message = null)
    : ApiException(400, ApiExceptionError.ALL_FIELDS_REQUIRED, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "The required fields for this method were not provided";
}

/// <summary>400 BAD_REQUEST</summary>
public class BadRequestException(string? message = null)
    : ApiException(400, ApiExceptionError.BAD_REQUEST, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "Something is wrong, is it me? Or you?";
}

/// <summary>409 CONFLICT</summary>
public class ConflictException(string? message = null)
    : ApiException(409, ApiExceptionError.CONFLICT, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description =
        "The request conflicts with the current state of the resource";
}

/// <summary>400 FAILED_TO_PARSE_REQUEST</summary>
public class FailedToParseRequestException(string? message = null)
    : ApiException(400, ApiExceptionError.FAILED_TO_PARSE_REQUEST, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "Failed to properly parse this request's contents";
}

/// <summary>403 FORBIDDEN</summary>
public class ForbiddenException(string? message = null)
    : ApiException(403, ApiExceptionError.FORBIDDEN, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "Access forbidden to this resource";
}

/// <summary>401 INVALID_USER_CREDENTIALS</summary>
public class InvalidUserCredentialsException(string? message = null)
    : ApiException(401, ApiExceptionError.INVALID_USER_CREDENTIALS, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "The provided user credentials are invalid";
}

/// <summary>503 NETWORK_ERROR</summary>
public class NetworkErrorException(string? message = null)
    : ApiException(503, ApiExceptionError.NETWORK_ERROR, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "Network service unreachable";
}

/// <summary>404 NOT_FOUND</summary>
public class NotFoundException(string? message = null)
    : ApiException(404, ApiExceptionError.NOT_FOUND, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "Couldn't find what you were looking for";
}

/// <summary>413 PAYLOAD_TOO_LARGE</summary>
public class PayloadTooLargeException(string? message = null)
    : ApiException(413, ApiExceptionError.PAYLOAD_TOO_LARGE, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "The request payload is too large";
}

/// <summary>429 TOO_MANY_REQUESTS</summary>
public class TooManyRequestsException(string? message = null)
    : ApiException(429, ApiExceptionError.TOO_MANY_REQUESTS, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "Too many requests, try again later";
}

/// <summary>401 UNAUTHENTICATED</summary>
public class UnauthenticatedException(string? message = null)
    : ApiException(401, ApiExceptionError.UNAUTHENTICATED, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "User unauthenticated for this request";
}

/// <summary>403 UNAUTHORIZED</summary>
public class UnauthorizedException(string? message = null)
    : ApiException(403, ApiExceptionError.UNAUTHORIZED, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "User unauthorized for this request";
}

/// <summary>500 UNKNOWN</summary>
public class UnknownException(string? message = null)
    : ApiException(500, ApiExceptionError.UNKNOWN, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "An unknown error occurred";
}

/// <summary>415 UNSUPPORTED_MEDIA_TYPE</summary>
public class UnsupportedMediaTypeException(string? message = null)
    : ApiException(415, ApiExceptionError.UNSUPPORTED_MEDIA_TYPE, message ?? Description)
{
    /// <summary>Default description</summary>
    public const string Description = "This media type is not supported";
}

/// <summary>422 VALIDATION_FAILED, with the invalid fields in <see cref="ApiException.Details"/></summary>
public class ValidationFailedException(
    IDictionary<string, string[]>? details = null,
    string? message = null
) : ApiException(422, ApiExceptionError.VALIDATION_FAILED, message ?? Description, details)
{
    /// <summary>Default description</summary>
    public const string Description = "One or more fields are invalid";

    /// <summary>Single invalid field</summary>
    public ValidationFailedException(string field, params string[] messages)
        : this(new Dictionary<string, string[]> { [field] = messages }) { }
}
