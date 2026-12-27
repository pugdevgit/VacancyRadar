using FastEndpoints.OpenApi;
using Microsoft.OpenApi;
using VacancyRadar.Api.Login;

namespace VacancyRadar.Api.OpenApi;

/// <summary>
/// The OpenAPI description of the Api and Swagger UI that shows it (TZ §8). Outside Development both are off
/// until the setting <c>Swagger:Enabled</c> turns them on.
/// </summary>
public static class ApiDescription
{
    private const string DocumentName = "v1";
    private const string DocumentPath = $"/openapi/{DocumentName}.json";

    public static IServiceCollection AddVacancyRadarOpenApi(
        this IServiceCollection services, IConfiguration configuration, bool withLogin)
    {
        services.OpenApiDocument(options =>
        {
            options.DocumentName = DocumentName;
            options.Title = "VacancyRadar API";
            options.Version = DocumentName;
            options.ShortSchemaNames = true;
            // It would ask for a finished token; the login below gets one itself.
            options.EnableJWTBearerAuth = false;
            if (withLogin)
            {
                options.AddAuth("Keycloak", DescribeLogin(configuration));
            }
        });
        return services;
    }

    public static WebApplication MapVacancyRadarOpenApi(this WebApplication app, bool withLogin)
    {
        if (app.Configuration.GetValue("Swagger:Enabled", defaultValue: app.Environment.IsDevelopment()))
        {
            app.MapOpenApi();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint(DocumentPath, DocumentName);
                if (withLogin)
                {
                    options.OAuthClientId(app.Configuration.GetLogin().ClientId);
                    options.OAuthUsePkce();
                }
            });
        }

        return app;
    }

    /// <summary>The button "Authorize" opens the login page of Keycloak.</summary>
    private static OpenApiSecurityScheme DescribeLogin(IConfiguration configuration)
    {
        // A wrong address is reported by the check of the settings, with a better message than here.
        var realm = configuration.GetLogin().Authority;
        return new()
        {
            Type = SecuritySchemeType.OAuth2,
            Flows = new()
            {
                AuthorizationCode = new()
                {
                    AuthorizationUrl = new($"{realm}/protocol/openid-connect/auth", UriKind.RelativeOrAbsolute),
                    TokenUrl = new($"{realm}/protocol/openid-connect/token", UriKind.RelativeOrAbsolute),
                    Scopes = new Dictionary<string, string>(),
                },
            },
        };
    }

    private static LoginOptions GetLogin(this IConfiguration configuration) =>
        configuration.GetSection(LoginOptions.SectionName).Get<LoginOptions>() ?? new();
}
