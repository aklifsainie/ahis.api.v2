using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ahis.template.identity.Contexts;
using ahis.template.identity.Services;
using ahis.template.test.TestFeatures.IdentityFeature;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace ahis.template.test.TestFeatures.AccountFeature;

public class ProfilePhotoTests
{
    private const string Path = "/api/account/profile-photo";

    private static byte[] MakeImage(SKEncodedImageFormat format, SKColor color, int width = 80)
    {
        using var bitmap = new SKBitmap(width, 40);
        bitmap.Erase(color);
        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
    }

    [Fact]
    public async Task RejectsInvalidOversizedAndIncompleteImages()
    {
        var png = MakeImage(SKEncodedImageFormat.Png, SKColors.Red);
        var jpg = MakeImage(SKEncodedImageFormat.Jpeg, SKColors.Blue);
        foreach (var bytes in new byte[][] { [], [1, 2, 3], png[..^1], jpg[..^2],
            MakeImage(SKEncodedImageFormat.Png, SKColors.Blue, 4097),
            new byte[ProfilePhotoProcessor.MaxBytes + 1] })
            Assert.Null(await ProfilePhotoProcessor.NormalizeAsync(bytes, default));
    }

    [Fact]
    public async Task CorrectsOrientationAndDropsExif()
    {
        using var source = new SKBitmap(40, 40);
        source.Erase(SKColors.Blue);
        using var canvas = new SKCanvas(source);
        using var paint = new SKPaint { Color = SKColors.Red };
        canvas.DrawRect(0, 0, 20, 40, paint);
        using var encoded = source.Encode(SKEncodedImageFormat.Jpeg, 95);
        var bytes = encoded.ToArray();
        var exif = Convert.FromHexString("FFE1002245786966000049492A0008000000010012010300010000000600000000000000");
        var jpeg = await ProfilePhotoProcessor.NormalizeAsync([..bytes[..2], ..exif, ..bytes[2..]], default);
        Assert.NotNull(jpeg);
        Assert.Equal(-1, jpeg.AsSpan().IndexOf("Exif"u8));
        using var result = SKBitmap.Decode(jpeg);
        Assert.Equal((256, 256), (result.Width, result.Height));
        Assert.True(result.GetPixel(128, 30).Red > 200);
        Assert.True(result.GetPixel(128, 225).Blue > 200);
    }

    [Fact]
    public async Task PrivateUploadsAreAtomicAndDoNotChangeAccountState()
    {
        await using var host = new IdentityPolicyHost { UseRealMediator = true };
        await host.InitializeAsync();
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Path)).StatusCode);
        var owner = await host.AddUserAsync("photo-owner");
        var other = await host.AddUserAsync("photo-other");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owner.Token);
        async Task<string?> Photo(HttpResponseMessage response)
        {
            var json = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, response.StatusCode + " " + json[..Math.Min(json.Length, 200)]);
            Assert.True(response.Headers.CacheControl?.NoStore);
            using var document = JsonDocument.Parse(json);
            return document.RootElement.GetProperty("data").GetProperty("photoBase64").GetString();
        }
        Assert.Null(await Photo(await client.GetAsync(Path)));
        var png = Convert.ToBase64String(MakeImage(SKEncodedImageFormat.Png, SKColors.Red));
        var jpg = Convert.ToBase64String(MakeImage(SKEncodedImageFormat.Jpeg, SKColors.Blue));
        Task<HttpResponseMessage> Put(string imageBase64) => client.PutAsJsonAsync(Path, new { imageBase64 });
        var first = await Task.WhenAll(Put(png), Put(jpg));
        var red = await Photo(first[0]);
        var blue = await Photo(first[1]);
        Assert.NotEqual(red, blue);
        Assert.Contains(await Photo(await client.GetAsync(Path)), new[] { red, blue });
        Assert.Equal(blue, await Photo(await Put(jpg)));
        Assert.Equal(HttpStatusCode.BadRequest, (await Put("bad")).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await Put(Convert.ToBase64String(new byte[2097153]))).StatusCode);
        Assert.Equal(blue, await Photo(await client.GetAsync(Path)));
        var rejected = await Put(png);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.NotNull(rejected.Headers.RetryAfter);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", other.Token);
        Assert.Null(await Photo(await client.GetAsync(Path)));
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        Assert.Single(await db.UserProfilePhotos.ToListAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(Path, new { imageBase64 = png, userId = "other" })).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await client.PutAsync(Path, new StringContent("text"))).StatusCode);
        var user = await db.Users.SingleAsync(u => u.UserName == "photo-owner");
        Assert.False(user.IsAccountConfigured);

        // Force a failed update only in this host's disposable LocalDB database.
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE [UserProfilePhoto] WITH NOCHECK ADD CONSTRAINT [RejectReplacement] CHECK (DATALENGTH([Jpeg]) = 0)");
        var account = scope.ServiceProvider.GetRequiredService<ahis.template.identity.Interfaces.IAccountService>();
        var failed = await account.SaveProfilePhotoAsync(user.Id, png, default);
        Assert.True(failed.IsFailed);
        var saved = await db.UserProfilePhotos.AsNoTracking().SingleAsync();
        Assert.Equal(blue, Convert.ToBase64String(saved.Jpeg));
        user.IsActive = false;
        await db.SaveChangesAsync();
        Assert.True((await account.GetProfilePhotoAsync(user.Id, default)).IsFailed);
        user.IsActive = true;
        user.IsDeleted = true;
        await db.SaveChangesAsync();
        Assert.True((await account.SaveProfilePhotoAsync(user.Id, png, default)).IsFailed);
    }
}
