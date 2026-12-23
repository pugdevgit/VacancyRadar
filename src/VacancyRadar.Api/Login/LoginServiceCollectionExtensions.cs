using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace VacancyRadar.Api.Login;

public static class LoginServiceCollectionExtensions
{
    /// <summary>
    /// Every request needs a token of the login server. The Api checks it itself: the signature with the public keys
    /// of the server, the issuer, the audience and the time.
    /// </summary>
    public static IServiceCollection AddLogin(this IServiceCollection services, IConfiguration configuration)
    {
        const string name = LoginOptions.SectionName;
        services.AddOptions<LoginOptions>()
            .Bind(configuration.GetSection(name))
            .Validate(o => IsAllowed(o.Authority, o), $"{name}:Authority must be an https address.")
            .Validate(o => o.MetadataAddress is null || IsAllowed(o.MetadataAddress, o), $"{name}:MetadataAddress must be an https address.")
            .Validate(o => o.Audience != "", $"{name}:Audience must be set, otherwise tokens for other programs would fit.")
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<IOptions<LoginOptions>>((jwt, login) =>
        {
            jwt.Authority = login.Value.Authority;
            jwt.Audience = login.Value.Audience;
            jwt.RequireHttpsMetadata = login.Value.RequireHttps;
            if (login.Value.MetadataAddress is { } address)
            {
                jwt.MetadataAddress = address;
            }

            // Keep the names from the token instead of the long ones of older .NET versions.
            jwt.MapInboundClaims = false;
            // The default of five minutes would double the life of a token.
            jwt.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
            jwt.Events = new JwtBearerEvents { OnAuthenticationFailed = WarnIfKeysAreMissingAsync };
        });

        // The user is found by the email, so anyone could enter the address of another user if it were not confirmed.
        services.AddAuthorizationBuilder().SetDefaultPolicy(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireClaim(LoginClaims.Email)
            .RequireClaim(LoginClaims.EmailVerified, "true")
            .Build());
        return services;
    }

    /// <summary>
    /// Without a login the endpoints stay as they are, only the rule changes: everyone may come in.
    /// Not AllowAnonymous for all endpoints: FastEndpoints keeps such a setting for the whole process.
    /// </summary>
    public static IServiceCollection AddOpenAccess(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder().SetDefaultPolicy(new AuthorizationPolicyBuilder().RequireAssertion(_ => true).Build());
        return services;
    }

    /// <summary>
    /// Without the keys every token is refused, and the library says only that the token is wrong.
    /// Without this line nobody would look for the cause in the login server.
    /// </summary>
    private static async Task WarnIfKeysAreMissingAsync(AuthenticationFailedContext context)
    {
        try
        {
            await context.Options.ConfigurationManager!.GetConfigurationAsync(context.HttpContext.RequestAborted);
        }
        catch (Exception ex) when (!context.HttpContext.RequestAborted.IsCancellationRequested)
        {
            context.HttpContext.RequestServices.GetRequiredService<ILogger<LoginOptions>>().LogWarning(
                ex, "Every token is refused: the keys of the login server cannot be read from {Address}", context.Options.MetadataAddress);
        }
    }

    private static bool IsAllowed(string address, LoginOptions options) =>
        Uri.TryCreate(address, UriKind.Absolute, out var url)
        && (url.Scheme == Uri.UriSchemeHttps || (!options.RequireHttps && url.Scheme == Uri.UriSchemeHttp));
}
