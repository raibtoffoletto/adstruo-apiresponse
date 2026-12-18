using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Adstruo.ApiResponse.Tests;

/// <summary>In-memory app wired as the README tells consumers to do it</summary>
public sealed class TestApp : IAsyncDisposable
{
    public const string UserHeader = "X-Test-User";
    public const string RoleHeader = "X-Test-Role";

    private readonly WebApplication _app;

    public HttpClient Client { get; }

    public IServiceProvider Services => _app.Services;

    private TestApp(WebApplication app)
    {
        _app = app;
        Client = app.GetTestClient();
    }

    public static async Task<TestApp> StartAsync(Action<WebApplication> mapEndpoints)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        builder.Services.AddApiResponse();
        builder.Services.AddValidation();
        builder.Services.AddOpenApi();
        builder
            .Services.AddAuthentication(TestAuthHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                TestAuthHandler.SchemeName,
                null
            );
        builder.Services.AddAuthorization();

        WebApplication app = builder.Build();

        app.UseApiResponse();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapOpenApi();
        mapEndpoints(app);

        await app.StartAsync();

        return new TestApp(app);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }

    /// <summary>Signs in when the user header is present, with the role from the role header</summary>
    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "Test";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserHeader, out var user))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            List<Claim> claims = [new(ClaimTypes.Name, user.ToString())];

            if (Request.Headers.TryGetValue(RoleHeader, out var role))
            {
                claims.Add(new(ClaimTypes.Role, role.ToString()));
            }

            ClaimsPrincipal principal = new(new ClaimsIdentity(claims, SchemeName));

            return Task.FromResult(
                AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName))
            );
        }
    }
}
