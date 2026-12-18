using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using ahis.template.api.ApiClientAuthentication;
using Microsoft.AspNetCore.RateLimiting;

namespace ahis.template.api;

public static class ApiRateLimits
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static void AddApiRateLimits(this IServiceCollection services, IConfiguration configuration, bool development)
    {
        int Limit(string name, int fallback)
        {
            var value = configuration.GetValue($"RateLimits:{name}", fallback);
            return value > 0 ? value : throw new InvalidOperationException($"RateLimits:{name} must be positive.");
        }

        var auth = Limit("AnonymousAuth", development ? 10 : 5);
        var recovery = Limit("Recovery", 5);
        var refresh = Limit("Refresh", 10);
        var passkeys = Limit("Passkey", 5);
        var security = Limit("AccountSecurity", development ? 10 : 5);
        var adminRead = Limit("AdminRead", development ? 120 : 5);
        var adminWrite = Limit("AdminWrite", development ? 30 : 5);
        var audit = Limit("AuditRead", development ? 60 : 5);
        var countryRead = Limit("CountryRead", development ? 120 : 10);
        var countryWrite = Limit("CountryWrite", development ? 30 : 10);

        services.AddRateLimiter(options =>
        {
            options.AddPolicy("AnonymousAuthPolicy", ctx => Fixed(Ip(ctx), auth));
            options.AddPolicy("RecoveryPolicy", ctx => Fixed(Ip(ctx), recovery));
            options.AddPolicy("RefreshPolicy", ctx => Fixed(Ip(ctx), refresh));
            options.AddPolicy("AuthenticatedSecurityPolicy", ctx => Fixed(Actor(ctx), security));
            options.AddPolicy("AdminReadPolicy", ctx => Fixed(Actor(ctx), adminRead));
            options.AddPolicy("AdminWritePolicy", ctx => Fixed(Actor(ctx), adminWrite));
            options.AddPolicy("AuditReadPolicy", ctx => Fixed(Actor(ctx), audit));
            options.AddPolicy("PasskeyPolicy", ctx =>
            {
                var id = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier);
                var owner = string.IsNullOrWhiteSpace(id) ? "anonymous" : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)));
                return Fixed($"passkey:{Ip(ctx)}:{owner}", passkeys);
            });
            options.AddPolicy("CountryTrafficPolicy", ctx =>
            {
                // All keys and methods for a client share its provisioned allowance.
                if (ctx.Features.Get<ApiClientRequestContext>() is { } client)
                    return Sliding($"api-client:{client.ClientDatabaseId}:{client.RateLimitPerMinute}", client.RateLimitPerMinute);

                var id = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";
                return HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method)
                    ? Sliding($"country-read:{id}", countryRead)
                    : Sliding($"country-write:{id}", countryWrite);
            });

            options.OnRejected = async (context, token) =>
            {
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                var delay = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry) ? retry : Window;
                response.Headers.RetryAfter = Math.Max(1, Math.Ceiling(delay.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                await response.WriteAsJsonAsync(new { Message = "Too many requests. Please try again later." }, cancellationToken: token);
            };
        });
    }

    private static string Ip(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    private static string Actor(HttpContext ctx) => ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? Ip(ctx);

    private static RateLimitPartition<string> Fixed(string key, int limit) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = Window,
            QueueLimit = 0
        });

    private static RateLimitPartition<string> Sliding(string key, int limit) =>
        RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = Window,
            SegmentsPerWindow = 4,
            QueueLimit = 0
        });
}
