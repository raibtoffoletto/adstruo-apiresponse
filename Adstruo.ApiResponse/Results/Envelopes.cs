using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Adstruo.ApiResponse;

// Plain types with the JSON shape of ApiResult, used only as the response types in the endpoint metadata.
// ApiExplorer ignores metadata whose type is both an IResult and an IEndpointMetadataProvider, as ApiResult is.
// The type names become the schema names in the OpenAPI document, so renaming one breaks generated clients.
// No property is nullable in the schema, because ApiResult omits null properties instead of writing them.

/// <summary>Successful response with data</summary>
internal sealed class Envelope<T>
{
    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("code")]
    public required int Code { get; init; }

    [JsonPropertyName("data")]
    [NotNull, DisallowNull]
    public required T Data { get; init; }
}

/// <summary>Successful response without data</summary>
internal sealed class StatusEnvelope
{
    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("code")]
    public required int Code { get; init; }
}

/// <summary>Error response</summary>
internal sealed class ErrorEnvelope
{
    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("code")]
    public required int Code { get; init; }

    [JsonPropertyName("error")]
    public required string Error { get; init; }

    [JsonPropertyName("message")]
    public required string Message { get; init; }

    [JsonPropertyName("details")]
    public IDictionary<string, string[]> Details { get; init; } = null!; // optional, but never null
}
