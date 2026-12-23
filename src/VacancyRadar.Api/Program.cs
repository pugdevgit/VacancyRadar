using FastEndpoints;
using VacancyRadar.Api.Features.Health;
using VacancyRadar.Api.Login;
using VacancyRadar.Api.OpenApi;
using VacancyRadar.Api.Tenants;
using VacancyRadar.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
var withLogin = builder.Configuration.GetTenantMode() == TenantMode.Multi;

builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddCurrentTenant(builder.Configuration);
if (withLogin)
{
    builder.Services.AddLogin(builder.Configuration);
}
else
{
    builder.Services.AddOpenAccess();
}

builder.Services.AddFastEndpoints();
builder.Services.AddVacancyRadarOpenApi(builder.Configuration, withLogin);
builder.Services.AddVacancyRadarHealthChecks();
// Problem Details (RFC 9457) for errors that FastEndpoints does not produce itself (TZ §8).
builder.Services.AddProblemDetails();

var app = builder.Build();

// Unhandled exceptions become a 500 Problem Details response without a stack trace; details go to the log.
app.UseExceptionHandler();
// Error responses without a body (404 for an unknown id or route, 401 without a token) get a Problem Details body.
app.UseStatusCodePages();
if (withLogin)
{
    app.UseAuthentication();
}

// Every endpoint asks the rules for permission unless it says otherwise, so a new one cannot be left open by mistake.
app.UseAuthorization();

app.UseFastEndpoints(config => config.Errors.UseProblemDetails());
app.MapVacancyRadarHealthChecks();
app.MapVacancyRadarOpenApi(withLogin);

app.Run();
