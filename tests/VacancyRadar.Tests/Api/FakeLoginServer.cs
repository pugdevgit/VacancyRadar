using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace VacancyRadar.Tests.Api;

/// <summary>
/// Publishes its keys like Keycloak, but makes any token a test asks for, also wrong ones. The Api reads the keys
/// over HTTP, so its real settings are tested.
/// </summary>
internal sealed class FakeLoginServer : IAsyncDisposable
{
    public const string Audience = "vacancyradar-api";

    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "key" };
    private readonly WebApplication _app;

    private FakeLoginServer(WebApplication app) => _app = app;

    public Uri Address => new(_app.Urls.Single() + "/realm");

    public static async Task<FakeLoginServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        var server = new FakeLoginServer(builder.Build());
        server._app.Urls.Add("http://127.0.0.1:0");
        server._app.MapGet("/realm/.well-known/openid-configuration", () => Results.Json(new Dictionary<string, string>
        {
            ["issuer"] = server.Address.AbsoluteUri,
            ["jwks_uri"] = server.Address + "/keys",
        }));
        server._app.MapGet("/realm/keys", () =>
        {
            var key = server._key.Rsa.ExportParameters(includePrivateParameters: false);
            return Results.Json(new
            {
                keys = new[]
                {
                    new
                    {
                        kty = "RSA", use = "sig", alg = "RS256", kid = server._key.KeyId,
                        n = Base64UrlEncoder.Encode(key.Modulus), e = Base64UrlEncoder.Encode(key.Exponent),
                    },
                },
            });
        });
        await server._app.StartAsync(TestContext.Current.CancellationToken);
        return server;
    }

    /// <summary>A token like the ones from Keycloak; pass a value to make it wrong in this one way.</summary>
    public string CreateToken(
        string? email = "user@example.com", bool? verified = true, string audience = Audience, string? issuer = null,
        TimeSpan? expiresIn = null, SecurityKey? key = null, bool signed = true)
    {
        var expires = DateTime.UtcNow + (expiresIn ?? TimeSpan.FromMinutes(5));
        var claims = new Dictionary<string, object> { ["sub"] = "1" };
        if (email is not null)
        {
            claims["email"] = email;
        }

        if (verified is not null)
        {
            claims["email_verified"] = verified;
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer ?? Address.AbsoluteUri,
            Audience = audience,
            IssuedAt = expires.AddMinutes(-5),
            NotBefore = expires.AddMinutes(-5),
            Expires = expires,
            Claims = claims,
            SigningCredentials = signed ? new SigningCredentials(key ?? _key, SecurityAlgorithms.RsaSha256) : null,
        });
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _key.Rsa.Dispose();
    }
}
