using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using VacancyRadar.Api.Login;

namespace VacancyRadar.Api.RateLimiting;

public static class RateLimitServiceCollectionExtensions
{
    /// <summary>
    /// Every user has a bucket of tokens: a request takes one, and new ones are added all the time. Short bursts are
    /// allowed, a long flood is answered with 429. The buckets are in memory, so every copy of the Api has its own.
    /// </summary>
    public static IServiceCollection AddRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        const string name = RateLimitOptions.SectionName;
        services.AddOptions<RateLimitOptions>()
            .Bind(configuration.GetSection(name))
            .Validate(o => o.Burst > 0, $"{name}:{nameof(RateLimitOptions.Burst)} must be above zero.")
            .Validate(o => o.PerSecond > 0, $"{name}:{nameof(RateLimitOptions.PerSecond)} must be above zero.")
            .ValidateOnStart();

        return services.AddRateLimiter(limiter =>
        {
            // The default is 503, as if the Api were broken.
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                RateLimitPartition.GetTokenBucketLimiter(WhoSends(http), _ =>
                {
                    var options = http.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
                    return new TokenBucketRateLimiterOptions
                    {
                        TokenLimit = options.Burst,
                        TokensPerPeriod = options.PerSecond,
                        ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                        // Refuse at once: waiting requests would take memory exactly when there are too many.
                        QueueLimit = 0,
                    };
                }));
        });
    }

    /// <summary>
    /// The user, if the token names one with a confirmed email; with any email somebody could use up the limit of another.
    /// All others, also with a wrong token, are counted by their address.
    /// </summary>
    private static string WhoSends(HttpContext http) =>
        http.User.HasClaim(LoginClaims.EmailVerified, "true") && http.User.FindFirst(LoginClaims.Email) is { Value: var email }
            ? $"user {email.ToLowerInvariant()}"
            : $"address {http.Connection.RemoteIpAddress}";
}
