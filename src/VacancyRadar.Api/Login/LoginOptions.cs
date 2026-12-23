namespace VacancyRadar.Api.Login;

/// <summary>The login server, section <c>Login</c>. Used only when the Api has several users.</summary>
public sealed class LoginOptions
{
    public const string SectionName = "Login";

    /// <summary>The address of the realm as the browser sees it. It is also the issuer in every token.</summary>
    public string Authority { get; init; } = "";

    /// <summary>
    /// Where the Api reads the public keys, if it cannot reach the server at <see cref="Authority"/>:
    /// inside Docker "localhost" is the container itself.
    /// </summary>
    public string? MetadataAddress { get; init; }

    /// <summary>Tokens made for another program are refused.</summary>
    public string Audience { get; init; } = "";

    /// <summary>The name under which Swagger UI logs in.</summary>
    public string ClientId { get; init; } = "";

    /// <summary>Off only while everything runs on one computer: whoever can change the answer could replace the keys.</summary>
    public bool RequireHttps { get; init; } = true;
}
