using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Adstruo.ApiResponse;

/// <summary>Setup and endpoint extensions</summary>
public static class ApiResponseExtensions
{
    /// <summary>
    /// Registers the exception handler and the problem details writer, and makes binding failures
    /// throw so they reach the handler
    /// </summary>
    public static IServiceCollection AddApiResponse(this IServiceCollection services)
    {
        // The problem details service uses the first writer that accepts the request,
        // so this one goes before the default writer, whenever AddProblemDetails was called.
        if (!services.Any(d => d.ImplementationType == typeof(ApiProblemDetailsWriter)))
        {
            services.Insert(
                0,
                ServiceDescriptor.Singleton<IProblemDetailsWriter, ApiProblemDetailsWriter>()
            );
        }

        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

        return services;
    }

    /// <summary>
    /// Adds the exception handler and the status code pages. Call it before authentication,
    /// authorization and the endpoints.
    /// </summary>
    public static IApplicationBuilder UseApiResponse(this IApplicationBuilder app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        return app;
    }

    /// <summary>Documents the error envelope for the given status codes in OpenAPI</summary>
    public static TBuilder ProducesApiErrors<TBuilder>(
        this TBuilder builder,
        params int[] statusCodes
    )
        where TBuilder : IEndpointConventionBuilder
    {
        foreach (int code in statusCodes)
        {
            builder.WithMetadata(ApiResult.Produces(code, typeof(ErrorEnvelope)));
        }

        return builder;
    }
}
