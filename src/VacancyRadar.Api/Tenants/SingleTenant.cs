using Microsoft.Extensions.Options;
using VacancyRadar.Core.Tenants;

namespace VacancyRadar.Api.Tenants;

/// <summary>Until there is a login, every request belongs to the user from the settings (TZ §8).</summary>
internal sealed class SingleTenant(IOptions<SingleTenantOptions> options, ITenantRepository tenants) : ICurrentTenant
{
    public Task<long> GetIdAsync(CancellationToken ct) => tenants.GetOrAddAsync(options.Value.Email, ct);
}
