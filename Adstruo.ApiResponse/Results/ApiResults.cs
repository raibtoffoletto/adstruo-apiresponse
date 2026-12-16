using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Adstruo.ApiResponse;

/// <summary>Factory methods for <see cref="ApiResult"/>. For errors, throw an <see cref="ApiException"/>.</summary>
public static class ApiResults
{
    /// <summary>200 with data</summary>
    public static ApiResult<T> Ok<T>(T data) => new() { Data = data };

    /// <summary>200 without data</summary>
    public static ApiResult Ok() => new();

    /// <summary>201 with data and a Location header</summary>
    public static ApiCreatedResult<T> Created<T>(string location, T data) =>
        new()
        {
            Code = StatusCodes.Status201Created,
            Location = location,
            Data = data,
        };

    /// <summary>204 without a body</summary>
    public static NoContent NoContent() => TypedResults.NoContent();
}
