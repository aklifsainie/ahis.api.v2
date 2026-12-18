using ahis.template.identity.Models.DTOs;
using ahis.template.identity.Models.Entities;
using FluentResults;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ahis.template.identity.Services;

public partial class AccountService
{
    public Task<Result<ProfilePhotoDto>> GetProfilePhotoAsync(string userId, CancellationToken ct) =>
        ProfilePhotoAsync(userId, null, ct);

    public Task<Result<ProfilePhotoDto>> SaveProfilePhotoAsync(string userId, string imageBase64, CancellationToken ct) =>
        ProfilePhotoAsync(userId, imageBase64 ?? "", ct);

    private async Task<Result<ProfilePhotoDto>> ProfilePhotoAsync(string userId, string? input, CancellationToken ct)
    {
        var operation = input is null ? "read" : "replace";
        Result<ProfilePhotoDto> Fail(PhotoFailure reason)
        {
            _logger.LogWarning("Profile photo {Operation} for {Actor}: {Outcome}", operation, userId, reason);
            return Result.Fail<ProfilePhotoDto>(reason.ToString());
        }

        try
        {
            if (!await _context.Users.AsNoTracking().AnyAsync(u =>
                u.Id == userId && u.IsActive && !u.IsDeleted, ct))
                return Fail(PhotoFailure.Forbidden);

            byte[]? bytes;
            if (input is null)
            {
                bytes = await _context.UserProfilePhotos.AsNoTracking()
                    .Where(p => p.UserId == userId).Select(p => p.Jpeg).SingleOrDefaultAsync(ct);
            }
            else
            {
                if (input.Length > ((ProfilePhotoProcessor.MaxBytes + 2) / 3) * 4)
                    return Fail(PhotoFailure.TooLarge);
                byte[] raw;
                try { raw = Convert.FromBase64String(input); }
                catch (FormatException) { return Fail(PhotoFailure.InvalidImage); }
                if (raw.Length > ProfilePhotoProcessor.MaxBytes) return Fail(PhotoFailure.TooLarge);
                if (Convert.ToBase64String(raw) != input) return Fail(PhotoFailure.InvalidImage);
                bytes = await ProfilePhotoProcessor.NormalizeAsync(raw, ct);
                if (bytes is null) return Fail(PhotoFailure.InvalidImage);
                await ReplacePhotoAsync(userId, bytes, ct);
            }
            _logger.LogInformation("Profile photo {Operation} for {Actor} succeeded", operation, userId);
            return Result.Ok(new ProfilePhotoDto(bytes is null ? null : Convert.ToBase64String(bytes)));
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return Fail(PhotoFailure.Unavailable);
        }
    }

    private async Task ReplacePhotoAsync(string userId, byte[] jpeg, CancellationToken ct)
    {
        var photos = _context.UserProfilePhotos.Where(p => p.UserId == userId);
        Task<int> Update() => photos.ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Jpeg, jpeg)
            .SetProperty(p => p.UpdatedUtc, DateTime.UtcNow), ct);

        if (await Update() != 0) return;
        var added = _context.UserProfilePhotos.Add(new UserProfilePhoto
        {
            UserId = userId, Jpeg = jpeg, UpdatedUtc = DateTime.UtcNow
        });
        try { await _context.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // A concurrent first upload inserted the user's row.
            added.State = EntityState.Detached;
            if (await Update() == 0) throw;
        }
    }
}
