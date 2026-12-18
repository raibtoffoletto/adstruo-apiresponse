using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;

namespace Adstruo.ApiResponse;

/// <summary>Structured API result without data</summary>
public class ApiResult : IResult, IEndpointMetadataProvider
{
    /// <summary>Request status: <see cref="ApiResultStatus.Ok"/> or <see cref="ApiResultStatus.Error"/></summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = ApiResultStatus.Ok;

    /// <summary>HTTP status code of the response</summary>
    [JsonPropertyName("code")]
    public int Code { get; init; } = StatusCodes.Status200OK;

    /// <summary>Error key in case of failure</summary>
    [JsonPropertyName("error")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Error { get; init; }

    /// <summary>Description of the error in case of failure</summary>
    [JsonPropertyName("message")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; init; }

    /// <summary>Validation errors: field → messages</summary>
    [JsonPropertyName("details")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IDictionary<string, string[]>? Details { get; init; }

    /// <summary>Writes the result as JSON, with the app's <c>JsonOptions</c></summary>
    public virtual Task ExecuteAsync(HttpContext httpContext)
    {
        httpContext.Response.StatusCode = Code;

        return httpContext.Response.WriteAsJsonAsync(this, GetType(), httpContext.RequestAborted);
    }

    /// <summary>Documents the 200 response for OpenAPI</summary>
    public static void PopulateMetadata(MethodInfo method, EndpointBuilder builder) =>
        builder.Metadata.Add(Produces(StatusCodes.Status200OK, typeof(StatusEnvelope)));

    internal static ApiResult FromException(ApiException ex) =>
        new()
        {
            Status = ApiResultStatus.Error,
            Code = ex.Code,
            Error = ex.Error,
            Message = ex.Message,
            Details = ex.Details,
        };

    // Takes an envelope type, not an ApiResult: ApiExplorer would ignore it (see Envelopes.cs)
    internal static ProducesResponseTypeMetadata Produces(int code, Type type) =>
        new(code, type, ["application/json"]);
}

/// <summary>Structured API result with data</summary>
public class ApiResult<T> : ApiResult, IEndpointMetadataProvider
{
    /// <summary>Data to be returned</summary>
    [JsonPropertyName("data")]
    [JsonPropertyOrder(1)] // after the base properties
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public T? Data { get; init; }

    /// <summary>Documents the 200 response for OpenAPI</summary>
    public static new void PopulateMetadata(MethodInfo method, EndpointBuilder builder) =>
        builder.Metadata.Add(Produces(StatusCodes.Status200OK, typeof(Envelope<T>)));
}

/// <summary>Structured API result with data, sent as 201 Created with a Location header</summary>
public class ApiCreatedResult<T> : ApiResult<T>, IEndpointMetadataProvider
{
    /// <summary>URI of the created resource</summary>
    [JsonIgnore]
    public string? Location { get; init; }

    /// <summary>Sets the Location header and writes the result</summary>
    public override Task ExecuteAsync(HttpContext httpContext)
    {
        httpContext.Response.Headers.Location = Location;

        return base.ExecuteAsync(httpContext);
    }

    /// <summary>Documents the 201 response for OpenAPI</summary>
    public static new void PopulateMetadata(MethodInfo method, EndpointBuilder builder) =>
        builder.Metadata.Add(Produces(StatusCodes.Status201Created, typeof(Envelope<T>)));
}
