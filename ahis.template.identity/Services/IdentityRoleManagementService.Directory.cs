using ahis.template.identity.Models.DTOs;
using ahis.template.identity.Models.Entities;
using FluentResults;
using Microsoft.EntityFrameworkCore;

namespace ahis.template.identity.Services;

public sealed partial class IdentityRoleManagementService
{
    private IQueryable<ApplicationUser> DirectoryUsers =>
        _context.Users.AsNoTracking().Where(user => !user.IsDeleted);

    public async Task<Result<IdentityRolePageDto<DirectoryCardDto>>> SearchDirectoryAsync(
        string? loginName, int pageNumber, int pageSize, CancellationToken ct)
    {
        var term = loginName?.Trim();
        if (term is null || term.Length is < 1 or > 256 || pageNumber < 1 || pageSize is < 1 or > 20)
            return Fail<IdentityRolePageDto<DirectoryCardDto>>("Validation", "Invalid login name or pagination.");

        var normalized = _normalizer.NormalizeName(term)!;
        var matches = DirectoryUsers.Where(u => u.NormalizedUserName != null && u.NormalizedUserName.Contains(normalized));
        var total = await matches.CountAsync(ct);
        var offset = (pageNumber - 1L) * pageSize;
        var cards = new List<DirectoryCardDto>();
        if (offset < total)
        {
            var rows = await matches.OrderBy(u => u.NormalizedUserName).ThenBy(u => u.Id)
                .Skip((int)offset).Take(pageSize)
                .Select(u => new { u.Id, u.UserName, u.Email }).ToListAsync(ct);
            var ids = rows.Select(u => u.Id).ToArray();
            var photos = await _context.UserProfilePhotos.AsNoTracking()
                .Where(p => ids.Contains(p.UserId) && p.Jpeg.Length <= 256 * 1024)
                .ToDictionaryAsync(p => p.UserId, p => p.Jpeg, ct);

            foreach (var user in rows)
            {
                var thumbnail = photos.TryGetValue(user.Id, out var jpeg)
                    ? await ProfilePhotoProcessor.NormalizeAsync(jpeg, ct, thumbnail: true)
                    : null;
                cards.Add(new(user.Id, user.UserName, user.Email,
                    thumbnail is null ? null : Convert.ToBase64String(thumbnail)));
            }
        }

        return Result.Ok(new IdentityRolePageDto<DirectoryCardDto>(cards, total, pageNumber, pageSize));
    }

    public async Task<Result<DirectoryProfileDto>> GetDirectoryProfileAsync(string userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return Fail<DirectoryProfileDto>("Validation", "A user ID is required.");

        var user = await DirectoryUsers.Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.FirstName, u.LastName, u.PhoneNumber, u.EmailConfirmed, u.PhoneNumberConfirmed })
            .SingleOrDefaultAsync(ct);
        if (user is null) return NotFound<DirectoryProfileDto>();

        var name = string.Join(' ', new[] { user.FirstName, user.LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return Result.Ok(new DirectoryProfileDto(user.Id, name.Length == 0 ? null : name,
            user.PhoneNumber, user.EmailConfirmed, user.PhoneNumberConfirmed));
    }
}
