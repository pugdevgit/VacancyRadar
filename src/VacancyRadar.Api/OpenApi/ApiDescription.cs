using FastEndpoints.OpenApi;

namespace VacancyRadar.Api.OpenApi;

/// <summary>
/// The OpenAPI description of the Api and Swagger UI that shows it (TZ §8). Both exist only in Development:
/// deployed services do not publish their structure.
/// </summary>
public static class ApiDescription
{
    private const string DocumentName = "v1";
    private const string DocumentPath = $"/openapi/{DocumentName}.json";

    public static IServiceCollection AddVacancyRadarOpenApi(this IServiceCollection services)
    {
        services.OpenApiDocument(options =>
        {
            options.DocumentName = DocumentName;
            options.Title = "VacancyRadar API";
            options.Version = DocumentName;
            options.ShortSchemaNames = true;
            // There is no login until stage 4, so the description must not offer a token field.
            options.EnableJWTBearerAuth = false;
        });
        return services;
    }

    public static WebApplication MapVacancyRadarOpenApi(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseSwaggerUI(options => options.SwaggerEndpoint(DocumentPath, DocumentName));
        }

        return app;
    }
}
