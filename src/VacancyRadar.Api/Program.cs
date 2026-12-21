using FastEndpoints;
using VacancyRadar.Api.Features.Health;
using VacancyRadar.Api.OpenApi;
using VacancyRadar.Api.Tenants;
using VacancyRadar.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddCurrentTenant(builder.Configuration);
builder.Services.AddFastEndpoints();
builder.Services.AddVacancyRadarOpenApi();
builder.Services.AddVacancyRadarHealthChecks();
// Problem Details (RFC 9457) for errors that FastEndpoints does not produce itself (TZ §8).
builder.Services.AddProblemDetails();

var app = builder.Build();

// Unhandled exceptions become a 500 Problem Details response without a stack trace; details go to the log.
app.UseExceptionHandler();
// Error responses without a body (404 for an unknown id or route) get a Problem Details body.
app.UseStatusCodePages();

app.UseFastEndpoints(config => config.Errors.UseProblemDetails());
app.MapVacancyRadarHealthChecks();
app.MapVacancyRadarOpenApi();

app.Run();
