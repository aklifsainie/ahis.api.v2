using System.Security.Claims;
using ahis.template.api;
using ahis.template.api.ApiClientAuthentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ahis.template.test.TestFeatures;

public class RateLimitTests
{
    [Fact]
    public async Task SeparateBudgetsAndCallerKeysPreserveCapacity()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RateLimits:AdminRead"] = "1",
            ["RateLimits:AdminWrite"] = "1",
            ["RateLimits:CountryRead"] = "1",
            ["RateLimits:CountryWrite"] = "1"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMetrics();
        services.AddApiRateLimits(config, development: true);
        await using var provider = services.BuildServiceProvider();
        var app = new ApplicationBuilder(provider);
        app.UseRateLimiter();
        app.Run(context => Task.CompletedTask);
        var pipeline = app.Build();

        async Task<int> Send(string policy, string method = "GET", string user = "one", ApiClientRequestContext? client = null)
        {
            var context = new DefaultHttpContext { RequestServices = provider };
            context.Request.Method = method;
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user)], "test"));
            if (client != null) context.Features.Set(client);
            context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new EnableRateLimitingAttribute(policy)), policy));
            await pipeline(context);
            if (context.Response.StatusCode == 429)
                Assert.InRange(int.Parse(context.Response.Headers.RetryAfter.ToString()), 1, 60);
            return context.Response.StatusCode;
        }

        Assert.Equal(200, await Send("AdminReadPolicy"));
        Assert.Equal(429, await Send("AdminReadPolicy"));
        Assert.Equal(200, await Send("AdminReadPolicy", user: "two"));
        Assert.Equal(200, await Send("AdminWritePolicy", "POST"));
        Assert.Equal(429, await Send("AdminWritePolicy", "PUT"));
        Assert.Equal(200, await Send("AuditReadPolicy"));
        Assert.Equal(200, await Send("AuthenticatedSecurityPolicy", "POST"));
        Assert.Equal(200, await Send("CountryTrafficPolicy"));
        Assert.Equal(429, await Send("CountryTrafficPolicy"));
        Assert.Equal(200, await Send("CountryTrafficPolicy", "POST"));
        Assert.Equal(429, await Send("CountryTrafficPolicy", "DELETE"));
        var client = new ApiClientRequestContext(Guid.NewGuid(), Guid.NewGuid(), 1);
        Assert.Equal(200, await Send("CountryTrafficPolicy", client: client));
        Assert.Equal(429, await Send("CountryTrafficPolicy", "POST", client: client with { KeyId = Guid.NewGuid() }));
    }

    [Theory]
    [InlineData("AdminReadPolicy", 120)]
    [InlineData("AdminWritePolicy", 30)]
    [InlineData("AuditReadPolicy", 60)]
    [InlineData("AuthenticatedSecurityPolicy", 10)]
    [InlineData("AuthenticatedSecurityPolicy", 5, "PUT", false)]
    [InlineData("AnonymousAuthPolicy", 10)]
    [InlineData("RecoveryPolicy", 5)]
    [InlineData("RefreshPolicy", 10)]
    [InlineData("PasskeyPolicy", 5)]
    [InlineData("CountryTrafficPolicy", 120)]
    [InlineData("CountryTrafficPolicy", 30, "PUT")]
    [InlineData("AdminReadPolicy", 5, "GET", false)]
    public async Task LimitsRejectOnlyAfterConfiguredAllowance(string policy, int limit, string method = "GET", bool development = true)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMetrics();
        services.AddApiRateLimits(new ConfigurationBuilder().Build(), development);
        await using var provider = services.BuildServiceProvider();
        var app = new ApplicationBuilder(provider);
        app.UseRateLimiter();
        app.Run(_ => Task.CompletedTask);
        var pipeline = app.Build();
        var endpoint = new Endpoint(null, new EndpointMetadataCollection(new EnableRateLimitingAttribute(policy)), policy);
        for (var i = 0; i <= limit; i++)
        {
            var context = new DefaultHttpContext { RequestServices = provider };
            context.Request.Method = method;
            context.SetEndpoint(endpoint);
            await pipeline(context);
            Assert.Equal(i == limit ? 429 : 200, context.Response.StatusCode);
        }
    }

    [Fact]
    public void InvalidLimitFailsAtStartup()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RateLimits:AdminRead"] = "0"
        }).Build();
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddApiRateLimits(config, development: true));
    }
}
