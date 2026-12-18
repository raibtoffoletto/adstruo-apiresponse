using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Adstruo.ApiResponse.Tests;

public record NewItem([property: Required] string Name, [property: Range(1, 100)] int Price);

public record Item(int Id, string Name);

public record NewOrder([property: Required] List<NewItem> Items);

public class HandlerTests : IAsyncLifetime
{
    private TestApp _app = null!;

    private HttpClient Client => _app.Client;

    public async Task InitializeAsync()
    {
        _app = await TestApp.StartAsync(app =>
        {
            app.MapGet("/items/{id:int}", (int id) => ApiResults.Ok(new Item(id, "item")))
                .WithName("GetItem");

            app.MapGet("/items-async/{id:int}", async (int id) =>
            {
                await Task.Yield();

                return ApiResults.Ok(new Item(id, "item"));
            });

            app.MapPost("/items", (NewItem item) =>
                    ApiResults.Created("/items/1", new Item(1, item.Name))
                )
                .ProducesApiErrors(400, 422);

            app.MapPost("/orders", (NewOrder order) => ApiResults.Ok(order.Items.Count));

            app.MapGet("/count", (int take) => ApiResults.Ok(take));

            app.MapGet("/throw/{key}", (string key) => ThrowBuiltIn(key));

            app.MapGet("/throw-app-key", IResult () =>
                throw new ApiException(401, "INVALID_TOKEN", "Token expired")
            );

            app.MapGet("/throw-validation", IResult () =>
                throw new ValidationFailedException("price", "Must be greater than 0.")
            );

            app.MapGet("/throw-unknown", IResult () =>
                throw new InvalidOperationException("SELECT * FROM secrets WHERE path='/etc'")
            );

            app.MapGet("/private", () => ApiResults.Ok()).RequireAuthorization();

            app.MapGet("/admin", () => ApiResults.Ok())
                .RequireAuthorization(policy => policy.RequireRole("admin"));
        });
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    private static readonly ApiException[] BuiltIns =
    [
        new AllFieldsRequiredException(),
        new BadRequestException(),
        new ConflictException(),
        new FailedToParseRequestException(),
        new ForbiddenException(),
        new InvalidUserCredentialsException(),
        new NetworkErrorException(),
        new NotFoundException(),
        new PayloadTooLargeException(),
        new TooManyRequestsException(),
        new UnauthenticatedException(),
        new UnauthorizedException(),
        new UnknownException(),
        new UnsupportedMediaTypeException(),
        new ValidationFailedException(),
    ];

    public static TheoryData<ApiException> BuiltInExceptions => new(BuiltIns);

    [Theory]
    [MemberData(nameof(BuiltInExceptions))]
    public async Task BuiltInException_WritesItsCodeKeyAndMessage(ApiException expected)
    {
        HttpResponseMessage response = await Client.GetAsync($"/throw/{expected.Error}");

        JsonElement body = await AssertError(response, expected.Code, expected.Error);
        Assert.Equal(expected.Message, body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task AppDefinedKey_WritesItsCodeKeyAndMessage()
    {
        HttpResponseMessage response = await Client.GetAsync("/throw-app-key");

        JsonElement body = await AssertError(response, 401, "INVALID_TOKEN");
        Assert.Equal("Token expired", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task ValidationFailedException_WritesDetails()
    {
        HttpResponseMessage response = await Client.GetAsync("/throw-validation");

        JsonElement body = await AssertError(response, 422, ApiExceptionError.VALIDATION_FAILED);
        Assert.Equal(
            ["status", "code", "error", "message", "details"],
            body.EnumerateObject().Select(p => p.Name).ToArray()
        );
        Assert.Equal(
            "Must be greater than 0.",
            body.GetProperty("details").GetProperty("price")[0].GetString()
        );
    }

    [Fact]
    public async Task UnknownException_Writes500WithoutLeakingTheMessage()
    {
        HttpResponseMessage response = await Client.GetAsync("/throw-unknown");

        JsonElement body = await AssertError(response, 500, ApiExceptionError.UNKNOWN);
        Assert.Equal(UnknownException.Description, body.GetProperty("message").GetString());
        Assert.DoesNotContain("secrets", body.GetRawText());
    }

    [Fact]
    public async Task Success_WritesEnvelope()
    {
        HttpResponseMessage response = await Client.GetAsync("/items/3");

        Assert.Equal(200, (int)response.StatusCode);
        JsonElement body = await ReadBody(response);
        Assert.Equal(ApiResultStatus.Ok, body.GetProperty("status").GetString());
        Assert.Equal(3, body.GetProperty("data").GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Created_Writes201AndLocation()
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/items",
            new { name = "chair", price = 10 }
        );

        Assert.Equal(201, (int)response.StatusCode);
        Assert.Equal("/items/1", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task BuiltInValidation_Writes422WithDetails()
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/items",
            new { name = "chair", price = 0 }
        );

        JsonElement body = await AssertError(response, 422, ApiExceptionError.VALIDATION_FAILED);
        Assert.Equal(["price"], DetailKeys(body));
    }

    [Fact]
    public async Task BuiltInValidation_NestedKeysUseJsonNames()
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/orders",
            new
            {
                items = new[] { new { name = "chair", price = 10 }, new { name = "", price = 0 } },
            }
        );

        JsonElement body = await AssertError(response, 422, ApiExceptionError.VALIDATION_FAILED);
        Assert.Equal(["items[1].name", "items[1].price"], DetailKeys(body).Order());
    }

    [Fact]
    public async Task MalformedJson_Writes400()
    {
        HttpResponseMessage response = await Client.PostAsync(
            "/items",
            new StringContent("{ \"name\": ", Encoding.UTF8, "application/json")
        );

        JsonElement body = await AssertError(
            response,
            400,
            ApiExceptionError.FAILED_TO_PARSE_REQUEST
        );
        Assert.Equal(
            FailedToParseRequestException.Description,
            body.GetProperty("message").GetString()
        );
    }

    [Fact]
    public async Task BadQueryValue_Writes400()
    {
        HttpResponseMessage response = await Client.GetAsync("/count?take=lots");

        await AssertError(response, 400, ApiExceptionError.FAILED_TO_PARSE_REQUEST);
    }

    [Fact]
    public async Task WrongContentType_Writes415()
    {
        HttpResponseMessage response = await Client.PostAsync(
            "/items",
            new StringContent("name=chair", Encoding.UTF8, "text/plain")
        );

        await AssertError(response, 415, ApiExceptionError.UNSUPPORTED_MEDIA_TYPE);
    }

    [Fact]
    public async Task UnknownRoute_Writes404()
    {
        HttpResponseMessage response = await Client.GetAsync("/nowhere");

        await AssertError(response, 404, ApiExceptionError.NOT_FOUND);
    }

    [Fact]
    public async Task WrongMethod_Writes405()
    {
        HttpResponseMessage response = await Client.DeleteAsync("/items/1");

        await AssertError(response, 405, ApiExceptionError.METHOD_NOT_ALLOWED);
    }

    [Fact]
    public async Task AuthChallenge_Writes401()
    {
        HttpResponseMessage response = await Client.GetAsync("/private");

        await AssertError(response, 401, ApiExceptionError.UNAUTHENTICATED);
    }

    [Fact]
    public async Task AuthForbid_Writes403()
    {
        HttpRequestMessage request = new(HttpMethod.Get, "/admin");
        request.Headers.Add(TestApp.UserHeader, "ana");

        HttpResponseMessage response = await Client.SendAsync(request);

        await AssertError(response, 403, ApiExceptionError.FORBIDDEN);
    }

    [Fact]
    public async Task Authorized_IsSuccessful()
    {
        HttpRequestMessage request = new(HttpMethod.Get, "/admin");
        request.Headers.Add(TestApp.UserHeader, "ana");
        request.Headers.Add(TestApp.RoleHeader, "admin");

        HttpResponseMessage response = await Client.SendAsync(request);

        Assert.Equal(200, (int)response.StatusCode);
    }

    // These read the generated document, not the endpoint metadata: ApiExplorer can drop metadata on the way.
    [Theory]
    [InlineData("/items/{id}", "get", "200", "EnvelopeOfItem")]
    [InlineData("/items-async/{id}", "get", "200", "EnvelopeOfItem")]
    [InlineData("/private", "get", "200", "StatusEnvelope")]
    [InlineData("/items", "post", "201", "EnvelopeOfItem")]
    [InlineData("/items", "post", "400", "ErrorEnvelope")]
    [InlineData("/items", "post", "422", "ErrorEnvelope")]
    public async Task OpenApi_DocumentsResponseSchema(
        string path,
        string method,
        string code,
        string schema
    )
    {
        JsonElement responses = await OpenApiResponses(path, method);

        Assert.Equal(
            $"#/components/schemas/{schema}",
            responses
                .GetProperty(code)
                .GetProperty("content")
                .GetProperty("application/json")
                .GetProperty("schema")
                .GetProperty("$ref")
                .GetString()
        );
    }

    [Fact]
    public async Task OpenApi_Created_DocumentsNo200()
    {
        JsonElement responses = await OpenApiResponses("/items", "post");

        Assert.Equal(
            ["201", "400", "422"],
            responses.EnumerateObject().Select(p => p.Name).Order()
        );
    }

    [Theory]
    [InlineData("EnvelopeOfItem", "status,code,data", "status,code,data")]
    [InlineData("StatusEnvelope", "status,code", "status,code")]
    [InlineData("ErrorEnvelope", "status,code,error,message,details", "status,code,error,message")]
    public async Task OpenApi_SchemaMatchesTheEnvelope(
        string name,
        string properties,
        string required
    )
    {
        JsonElement document = await ReadBody(await Client.GetAsync("/openapi/v1.json"));
        JsonElement schema = document
            .GetProperty("components")
            .GetProperty("schemas")
            .GetProperty(name);

        Assert.Equal(
            properties.Split(','),
            schema.GetProperty("properties").EnumerateObject().Select(p => p.Name)
        );
        Assert.Equal(
            required.Split(','),
            schema.GetProperty("required").EnumerateArray().Select(p => p.GetString())
        );
    }

    [Fact]
    public async Task OpenApi_OmittedPropertiesAreNotNullable()
    {
        JsonElement document = await ReadBody(await Client.GetAsync("/openapi/v1.json"));
        JsonElement schemas = document.GetProperty("components").GetProperty("schemas");

        JsonElement data = schemas
            .GetProperty("EnvelopeOfItem")
            .GetProperty("properties")
            .GetProperty("data");
        JsonElement details = schemas
            .GetProperty("ErrorEnvelope")
            .GetProperty("properties")
            .GetProperty("details");

        Assert.Equal("#/components/schemas/Item", data.GetProperty("$ref").GetString());
        Assert.Equal("object", details.GetProperty("type").ToString());
    }

    private async Task<JsonElement> OpenApiResponses(string path, string method)
    {
        JsonElement document = await ReadBody(await Client.GetAsync("/openapi/v1.json"));

        return document
            .GetProperty("paths")
            .GetProperty(path)
            .GetProperty(method)
            .GetProperty("responses");
    }

    private static IResult ThrowBuiltIn(string key) => throw BuiltIns.First(ex => ex.Error == key);

    private static async Task<JsonElement> AssertError(
        HttpResponseMessage response,
        int code,
        string error
    )
    {
        Assert.Equal(code, (int)response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        JsonElement body = await ReadBody(response);
        Assert.Equal(ApiResultStatus.Error, body.GetProperty("status").GetString());
        Assert.Equal(code, body.GetProperty("code").GetInt32());
        Assert.Equal(error, body.GetProperty("error").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("message").GetString()));

        return body;
    }

    private static string[] DetailKeys(JsonElement body) =>
        body.GetProperty("details").EnumerateObject().Select(p => p.Name).ToArray();

    private static async Task<JsonElement> ReadBody(HttpResponseMessage response)
    {
        using JsonDocument document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync()
        );

        return document.RootElement.Clone();
    }
}
