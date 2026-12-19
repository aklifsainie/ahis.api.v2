using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ahis.template.application.Interfaces.Services;
using ahis.template.infrastructure.Contexts;
using ahis.template.infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace ahis.template.test.TestFeatures.IdentityFeature;

public sealed class ApiClientReadTest
{
    private const string Directory = "/api/apiclient";

    [Fact]
    public async Task AdminReadsExposeOnlyMetadataAndShareReadQuota()
    {
        await using var host = new IdentityPolicyHost();
        await host.InitializeAsync();
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        var service = scope.ServiceProvider.GetRequiredService<IApiClientService>();
        var created = await service.CreateClientAsync(new()
        {
            ClientId = "lab-01", ClientName = "Lab portal", Permissions = ["country.read"]
        }, "actor");
        var audits = await db.AuditLog.CountAsync();
        var (token, _) = await host.AddUserAsync("admin", "Superadmin");
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var keys = $"{Directory}/{created.Id}/keys";

        var row = await ReadRow(Directory + "?search=%20LAB%20");
        Fields(row, "id", "clientId", "clientName", "permissions", "isActive", "rateLimitPerMinute");
        Assert.Equal(created.Id, row.GetProperty("id").GetGuid());
        Assert.Equal("country.read", row.GetProperty("permissions")[0].GetString());
        var key = await ReadRow(keys);
        Fields(key, "id", "keyName", "keyPrefix", "expiresAt", "status");
        Assert.Equal(created.KeyPrefix, key.GetProperty("keyPrefix").GetString());
        Assert.Equal(JsonValueKind.Null, key.GetProperty("expiresAt").ValueKind);
        Assert.Equal("Active", key.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Directory + "/invalid/keys")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Directory}/{Guid.NewGuid()}/keys")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(keys + "?pageSize=101")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Directory + "?pageNumber=abc")).StatusCode);
        foreach (var path in new[] { Directory, keys })
        {
            using var limited = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
            Assert.NotNull(limited.Headers.RetryAfter);
            Assert.True(limited.Headers.CacheControl?.NoStore);
        }
        Assert.Equal(audits, await db.AuditLog.CountAsync());

        async Task<JsonElement> ReadRow(string path)
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var page = json.RootElement;
            Fields(page, "data", "totalCount", "pageNumber", "pageSize");
            Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
            Assert.Equal(1, page.GetProperty("pageNumber").GetInt32());
            Assert.Equal(20, page.GetProperty("pageSize").GetInt32());
            return Assert.Single(page.GetProperty("data").EnumerateArray()).Clone();
        }

        static void Fields(JsonElement row, params string[] names) =>
            Assert.Equal(names.Order(), row.EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public async Task ReadValidationAndWriteProofsUseSeparateQuotas()
    {
        await using var host = new IdentityPolicyHost();
        await host.InitializeAsync();
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        var (token, _) = await host.AddUserAsync("admin", "Superadmin");
        await host.AssignRoleAsync(await host.GetUserIdAsync("admin"), "Superadmin");
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var search = new string('x', 128);
        using var empty = await client.GetAsync($"{Directory}?search=%20{search}%20&pageSize=100&pageNumber=2147483647");
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        foreach (var query in new[] { $"search={search}x", "pageSize=", "pageNumber=0", "pageSize=-1" })
        {
            using var bad = await client.GetAsync($"{Directory}?{query}");
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
            using var json = JsonDocument.Parse(await bad.Content.ReadAsStringAsync());
            Assert.True(json.RootElement.TryGetProperty("message", out _));
        }

        var id = Guid.NewGuid();
        foreach (var path in new[] { Directory, $"{Directory}/{id}/keys", $"{Directory}/{id}/deactivate",
                     $"{Directory}/{id}/keys/{Guid.NewGuid()}/revoke", Directory })
        {
            using var body = System.Net.Http.Json.JsonContent.Create(new { clientId = "test", clientName = "Test", keyName = "test", reason = "test" });
            using var response = await client.PostAsync(path, body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("Unable to authorize API-client administration", await response.Content.ReadAsStringAsync());
        }
        using var limited = await client.PostAsync(Directory, null);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [Fact]
    public async Task LiteralSearchStablePagesAndKeyLifecycle()
    {
        await using var host = new IdentityPolicyHost();
        await host.InitializeAsync();
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        var now = DateTimeOffset.UtcNow.AddDays(1);
        var service = new ApiClientService(db, scope.ServiceProvider.GetRequiredService<ICurrentUserService>(), new Clock(now));
        var first = await service.CreateClientAsync(new() { ClientId = "alpha%_[!", ClientName = "Portal" }, "actor");
        await service.CreateClientAsync(new() { ClientId = "beta", ClientName = "Portal" }, "actor");
        var emptyId = Guid.NewGuid();
        db.ApiClients.Add(new() { Id = emptyId, ClientName = "Other", ClientId = "empty", CreatedAt = now.UtcDateTime });
        await db.SaveChangesAsync();
        var issued = await service.CreateKeyAsync(first.Id, new() { KeyName = "Rotation", ExpiresAt = now.UtcDateTime }, "actor");
        db.ChangeTracker.Clear();

        foreach (var search in new[] { "ALPHA", "%", "_", "[", "!", "%_[!" })
        {
            var match = Assert.Single((await service.GetClientsAsync(search, 1, 20, default)).Data);
            Assert.Equal(first.Id, match.Id);
            Assert.Empty(match.Permissions);
        }
        Assert.Empty((await service.GetClientsAsync("absent", 1, 20, default)).Data);
        var all = await service.GetClientsAsync("pOrT", 1, 20, default);
        Assert.Equal(2, all.TotalCount);
        for (var i = 0; i < 2; i++)
            Assert.Equal(all.Data[i].Id, Assert.Single((await service.GetClientsAsync("portal", i + 1, 1, default)).Data).Id);
        var beyond = await service.GetClientsAsync(null, int.MaxValue, 100, default);
        Assert.Equal(3, beyond.TotalCount);
        Assert.Empty(beyond.Data);
        Assert.Empty((await service.GetKeysAsync(emptyId, 1, 20, default))!.Data);
        var page = (await service.GetKeysAsync(first.Id, 1, 20, default))!;
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(issued.KeyId, page.Data[0].Id);
        Assert.Equal("Expired", page.Data[0].Status);
        Assert.Equal(DateTimeKind.Utc, page.Data[0].ExpiresAt!.Value.Kind);
        Assert.Equal(first.KeyPrefix, page.Data[1].KeyPrefix);
        Assert.Empty(db.ChangeTracker.Entries());

        await service.RevokeKeyAsync(first.Id, issued.KeyId, "rotation", "actor");
        Assert.Equal("Revoked", (await service.GetKeysAsync(first.Id, 1, 1, default))!.Data.Single().Status);
        await db.ApiClientKey.Where(k => k.ApiClientId == first.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(k => k.CreatedAt, now.UtcDateTime));
        var ordered = await db.ApiClientKey.Where(k => k.ApiClientId == first.Id)
            .OrderBy(k => k.Id).Select(k => k.Id).ToListAsync();
        for (var i = 0; i < ordered.Count; i++)
            Assert.Equal(ordered[i], (await service.GetKeysAsync(first.Id, i + 1, 1, default))!.Data.Single().Id);
        var pastEnd = (await service.GetKeysAsync(first.Id, int.MaxValue, 100, default))!;
        Assert.Empty(pastEnd.Data);
        Assert.Equal(2, pastEnd.TotalCount);

        await service.DeactivateClientAsync(first.Id, "closed", "actor");
        Assert.False((await service.GetClientsAsync("alpha", 1, 20, default)).Data.Single().IsActive);
        Assert.All((await service.GetKeysAsync(first.Id, 1, 20, default))!.Data, k => Assert.Equal("Revoked", k.Status));
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
