using ahis.template.application.Shared;
using ahis.template.application.Shared.Mediator;
using ahis.template.identity.Interfaces;
using FluentResults;

namespace ahis.template.application.Features.IdentityRoleManagementFeatures;

public sealed record DirectoryCard(string UserId, string? Username, string? Email, string? PhotoBase64);
public sealed record DirectoryProfile(string UserId, string? DisplayName, string? PhoneNumber,
    bool EmailConfirmed, bool PhoneNumberConfirmed);

public sealed record SearchDirectoryQuery(string? LoginName, int PageNumber, int PageSize)
    : IRequest<Result<PagedResult<List<DirectoryCard>>>>;
public sealed record DirectoryProfileQuery(string UserId) : IRequest<Result<DirectoryProfile>>;

public sealed class DirectoryQueryHandler(IIdentityRoleManagementService service) :
    IRequestHandler<SearchDirectoryQuery, Result<PagedResult<List<DirectoryCard>>>>,
    IRequestHandler<DirectoryProfileQuery, Result<DirectoryProfile>>
{
    public async Task<Result<PagedResult<List<DirectoryCard>>>> Handle(SearchDirectoryQuery query, CancellationToken ct)
    {
        var result = await service.SearchDirectoryAsync(query.LoginName, query.PageNumber, query.PageSize, ct);
        if (result.IsFailed) return Result.Fail<PagedResult<List<DirectoryCard>>>(result.Errors);

        var page = result.Value;
        var cards = page.Items.Select(x => new DirectoryCard(x.UserId, x.Username, x.Email, x.PhotoBase64)).ToList();
        return Result.Ok(new PagedResult<List<DirectoryCard>>(cards, page.TotalCount, page.PageNumber, page.PageSize));
    }

    public async Task<Result<DirectoryProfile>> Handle(DirectoryProfileQuery query, CancellationToken ct)
    {
        var result = await service.GetDirectoryProfileAsync(query.UserId, ct);
        if (result.IsFailed) return Result.Fail<DirectoryProfile>(result.Errors);

        var user = result.Value;
        return Result.Ok(new DirectoryProfile(user.UserId, user.DisplayName, user.PhoneNumber,
            user.EmailConfirmed, user.PhoneNumberConfirmed));
    }
}
