using VacancyRadar.Api.Login;
using VacancyRadar.Core.Tenants;

namespace VacancyRadar.Api.Tenants;

/// <summary>
/// The user named in the token. Requests never say themselves whose data they want, so nobody can ask for the data of others.
/// The user is added on the first request.
/// </summary>
internal sealed class LoggedInTenant(IHttpContextAccessor http, ITenantRepository tenants) : ICurrentTenant
{
    public Task<long> GetIdAsync(CancellationToken ct)
    {
        var email = http.HttpContext?.User.FindFirst(LoginClaims.Email)?.Value
            ?? throw new InvalidOperationException("There is no email in the token, although the login rules require it.");
        return tenants.GetOrAddAsync(email, ct);
    }
}
