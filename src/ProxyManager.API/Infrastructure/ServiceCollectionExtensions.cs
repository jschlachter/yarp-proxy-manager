using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using West94.ProxyManager.API.Options;
using Microsoft.OpenApi;
using West94.ProxyManager.Infrastructure.Extensions;
using West94.ProxyManager.Infrastructure.Options;

namespace West94.ProxyManager.API.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers PostgreSQL-backed repository implementations and the migration hosted service.</summary>
    public static IServiceCollection AddProxyManagerServices(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.Section));
        services.AddProxyManagerInfrastructure();
        return services;
    }

    /// <summary>
    /// Registers authorization with the <c>Admin</c> policy: a <c>groups</c> claim containing
    /// <c>Authorization:AdminGroup</c>, else the UI's <c>ADMIN_GROUP_CLAIM</c>, else
    /// <c>proxy-admins</c>. The group is read through options when the policy is built, so test
    /// hosts can override it.
    /// </summary>
    public static IServiceCollection AddProxyManagerAuthorization(
        this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(AdminAuthorizationOptions.Section);
        services.AddOptions<AdminAuthorizationOptions>()
            .Bind(section)
            .Configure(options =>
            {
                if (string.IsNullOrWhiteSpace(section[nameof(AdminAuthorizationOptions.AdminGroup)])
                    && configuration[AdminAuthorizationOptions.UiAdminGroupKey] is { Length: > 0 } uiGroup)
                {
                    options.AdminGroup = uiGroup;
                }
            });
        services.AddAuthorization();
        services.AddOptions<AuthorizationOptions>()
            .Configure<IOptions<AdminAuthorizationOptions>>((options, admin) =>
                options.AddPolicy(AdminAuthorizationOptions.PolicyName, policy => policy
                    .RequireAuthenticatedUser()
                    .RequireClaim("groups", admin.Value.AdminGroup)));

        return services;
    }

    /// <summary>
    /// Turns unhandled exceptions into a 500 problem response (paired with <c>UseExceptionHandler()</c>).
    /// A failed write rolls back its transaction (ADR 0006), so the detail tells the user the change
    /// was not saved. Exception text is never included.
    /// </summary>
    public static IServiceCollection AddProxyManagerProblemDetails(this IServiceCollection services) =>
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            if (context.Exception is null)
                return;

            context.ProblemDetails.Detail = HttpMethods.IsGet(context.HttpContext.Request.Method)
                || HttpMethods.IsHead(context.HttpContext.Request.Method)
                ? "An unexpected error occurred."
                : "The change was not saved.";
        });

    /// <summary>Registers OpenAPI with JWT Bearer security scheme and operation-level security requirements.</summary>
    public static IServiceCollection AddProxyManagerOpenApi(this IServiceCollection services)
    {
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, context, ct) =>
            {
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
                {
                    ["Bearer"] = new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.Http,
                        Scheme = "bearer",
                        BearerFormat = "JWT",
                        Description = "Enter your JWT Bearer token from Authentik."
                    }
                };
                return Task.CompletedTask;
            });

            options.AddOperationTransformer((operation, context, ct) =>
            {
                var requiresAuth = context.Description.ActionDescriptor.EndpointMetadata
                    .OfType<IAuthorizeData>()
                    .Any();

                if (requiresAuth)
                {
                    operation.Security =
                    [
                        new OpenApiSecurityRequirement
                        {
                            [new OpenApiSecuritySchemeReference("Bearer")] = []
                        }
                    ];
                }

                return Task.CompletedTask;
            });
        });

        return services;
    }
}
