using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Xunit;

namespace Adstruo.ApiResponse.Tests;

public class ResultTests
{
    [Fact]
    public async Task Ok_WithData_WritesEnvelope()
    {
        (HttpContext context, JsonElement body) = await Execute(ApiResults.Ok(new { Id = 7 }));

        Assert.Equal(200, context.Response.StatusCode);
        Assert.StartsWith("application/json", context.Response.ContentType);
        Assert.Equal(ApiResultStatus.Ok, body.GetProperty("status").GetString());
        Assert.Equal(200, body.GetProperty("code").GetInt32());
        Assert.Equal(7, body.GetProperty("data").GetProperty("id").GetInt32());
        Assert.Equal(
            ["status", "code", "data"],
            body.EnumerateObject().Select(p => p.Name).ToArray()
        );
    }

    [Fact]
    public async Task Ok_WithoutData_WritesStatusAndCodeOnly()
    {
        (HttpContext context, JsonElement body) = await Execute(ApiResults.Ok());

        Assert.Equal(200, context.Response.StatusCode);
        Assert.Equal(["status", "code"], body.EnumerateObject().Select(p => p.Name).ToArray());
    }

    [Fact]
    public async Task Ok_WithNullData_OmitsData()
    {
        (_, JsonElement body) = await Execute(ApiResults.Ok<string?>(null));

        Assert.False(body.TryGetProperty("data", out _));
    }

    [Fact]
    public async Task Created_Writes201AndLocation()
    {
        (HttpContext context, JsonElement body) = await Execute(
            ApiResults.Created("/events/1", new { Id = 1 })
        );

        Assert.Equal(201, context.Response.StatusCode);
        Assert.Equal("/events/1", context.Response.Headers.Location.ToString());
        Assert.Equal(201, body.GetProperty("code").GetInt32());
        Assert.Equal(1, body.GetProperty("data").GetProperty("id").GetInt32());
        Assert.False(body.TryGetProperty("location", out _));
    }

    [Fact]
    public void NoContent_Returns204()
    {
        NoContent result = ApiResults.NoContent();

        Assert.Equal(204, result.StatusCode);
    }

    [Fact]
    public void ApiException_WithoutMessage_UsesStatusCodeDescription()
    {
        ApiException ex = new(401, "INVALID_TOKEN");

        Assert.Equal(UnauthenticatedException.Description, ex.Message);
        Assert.Equal("INVALID_TOKEN", ex.Error);
        Assert.Null(ex.Details);
    }

    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(10, 10, 1)]
    [InlineData(11, 10, 2)]
    [InlineData(5, 0, 0)]
    public void ApiPage_TotalPages(int totalItems, int pageSize, int expected)
    {
        ApiPage<int> page = new([], 1, pageSize, totalItems);

        Assert.Equal(expected, page.TotalPages);
    }

    [Fact]
    public async Task ApiPage_SerializesAsData()
    {
        (_, JsonElement body) = await Execute(ApiResults.Ok(new ApiPage<int>([1, 2], 2, 2, 5)));

        JsonElement data = body.GetProperty("data");
        Assert.Equal(2, data.GetProperty("items").GetArrayLength());
        Assert.Equal(2, data.GetProperty("page").GetInt32());
        Assert.Equal(2, data.GetProperty("pageSize").GetInt32());
        Assert.Equal(5, data.GetProperty("totalItems").GetInt32());
        Assert.Equal(3, data.GetProperty("totalPages").GetInt32());
    }

    private static async Task<(HttpContext, JsonElement)> Execute(IResult result)
    {
        DefaultHttpContext context = new();
        using MemoryStream stream = new();
        context.Response.Body = stream;

        await result.ExecuteAsync(context);

        stream.Position = 0;
        using JsonDocument document = await JsonDocument.ParseAsync(stream);

        return (context, document.RootElement.Clone());
    }
}
