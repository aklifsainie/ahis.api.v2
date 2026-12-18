using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ahis.template.application.Features.IdentityRoleManagementFeatures;
using ahis.template.domain.Security;
using ahis.template.identity.Contexts;
using ahis.template.identity.Interfaces;
using ahis.template.identity.Models.Entities;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace ahis.template.test.TestFeatures.IdentityFeature;

public class DirectoryTests
{
    private const string Users = "/api/admin/identity/users";

    [Fact]
    public async Task DirectoryFiltersBeforePagingAndReturnsOnlyApprovedFields()
    {
        await using var host = new IdentityPolicyHost { UseRealMediator = true };
        await host.InitializeAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        foreach (var name in new[] { "a%_[x].", "a%_[x].b", "aXXx.", "a%_[x].deleted" })
            db.Users.Add(new ApplicationUser
            {
                Id = name, UserName = name, NormalizedUserName = name.ToUpperInvariant(),
                IsDeleted = name.EndsWith("deleted"), IsActive = false, FirstName = "Test", LastName = "Person"
            });
        using var bitmap = new SKBitmap(256, 256);
        bitmap.Erase(SKColors.Blue);
        using var jpeg = bitmap.Encode(SKEncodedImageFormat.Jpeg, 88);
        db.UserProfilePhotos.Add(new UserProfilePhoto { UserId = "a%_[x].", Jpeg = jpeg.ToArray() });
        await db.SaveChangesAsync();

        var service = scope.ServiceProvider.GetRequiredService<IIdentityRoleManagementService>();
        var handler = new DirectoryQueryHandler(service);
        foreach (var invalid in new SearchDirectoryQuery[] { new(null, 1, 20), new("  ", 1, 20),
            new(new string('x', 257), 1, 20), new("x", 0, 1), new("x", 1, 0), new("x", 1, 21) })
            Assert.True((await handler.Handle(invalid, default)).IsFailed);
        var full = await handler.Handle(new SearchDirectoryQuery(" A%_[X].B ", 1, 20), default);
        Assert.Equal("a%_[x].b", Assert.Single(full.Value.Data).Username);
        var empty = await handler.Handle(new SearchDirectoryQuery("x", int.MaxValue, 20), default);
        Assert.Empty(empty.Value.Data);
        Assert.Equal(3, empty.Value.TotalCount);
        Assert.Empty((await handler.Handle(new SearchDirectoryQuery(new string('x', 256), 1, 20), default)).Value.Data);

        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        await host.AddPasswordUserAsync("reader", rolePermission: HumanPermissionCatalog.DirectoryRead);
        client.DefaultRequestHeaders.Authorization = new("Bearer", await host.LoginAsync("reader"));
        var search = Users + "?loginName=" + Uri.EscapeDataString(" %_[X]. ") + "&pageSize=1";
        var first = await client.GetFromJsonAsync<JsonElement>(search);
        Assert.Equal(2, first.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, first.GetProperty("pageNumber").GetInt32());
        var card = Assert.Single(first.GetProperty("data").EnumerateArray());
        Assert.Equal(new[] { "email", "photoBase64", "userId", "username" }, card.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal("a%_[x].", card.GetProperty("username").GetString());
        var bytes = card.GetProperty("photoBase64").GetBytesFromBase64();
        Assert.InRange(bytes.Length, 1, 32768);
        Assert.Equal(0xff, bytes[0]);
        using var photo = SKBitmap.Decode(bytes);
        Assert.Equal((96, 96), (photo.Width, photo.Height));
        var second = await client.GetFromJsonAsync<JsonElement>(search + "&pageNumber=2");
        var next = Assert.Single(second.GetProperty("data").EnumerateArray());
        Assert.Equal("a%_[x].b", next.GetProperty("userId").GetString());
        Assert.Equal(JsonValueKind.Null, next.GetProperty("photoBase64").ValueKind);
        var profile = (await client.GetFromJsonAsync<JsonElement>(Users + "/aXXx.")).GetProperty("data");
        Assert.Equal(new[] { "displayName", "emailConfirmed", "phoneNumber", "phoneNumberConfirmed", "userId" },
            profile.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal("Test Person", profile.GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("phoneNumber").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Users + "/" + Uri.EscapeDataString("a%_[x].deleted"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Users + "/missing")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Users + "/target/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(Users + "/target/roles", new { roleIds = Array.Empty<string>() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(Users + "/target/disable", null)).StatusCode);
    }

    [Fact]
    public async Task DirectoryEnforcesBearerPermissionNoStoreAndSharedReadLimit()
    {
        await using var host = new IdentityPolicyHost { UseRealMediator = true };
        await host.InitializeAsync();
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        async Task Check(string suffix, int expected)
        {
            using var response = await client.GetAsync(Users + suffix);
            Assert.Equal(expected, (int)response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }

        await Check("", 401);
        client.DefaultRequestHeaders.Add("X-API-Key", "country-read");
        await Check("/target", 401);
        client.DefaultRequestHeaders.Remove("X-API-Key");
        client.DefaultRequestHeaders.Authorization = new("Bearer",
            await host.AddPermissionTokenAsync("expired", HumanPermissionCatalog.DirectoryRead, expired: true));
        await Check("", 401);
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await host.AddUserAsync("ordinary")).Token);
        await Check("?loginName=test", 403);
        await Check("/target", 403);
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await host.AddUserAsync("admin", "Superadmin")).Token);
        await Check("", 400);
        await Check("?loginName=x&pageSize=21", 400);
        await Check("?loginName=x&pageNumber=bad", 400);
        await Check("?loginName=absent", 200);
        await Check("/" + await host.GetUserIdAsync("ordinary"), 200);
        await Check("?loginName=test", 429);
    }
}
