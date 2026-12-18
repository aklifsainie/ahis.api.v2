using ahis.template.application.Interfaces.Services;
using ahis.template.application.Shared.Mediator;
using ahis.template.identity.Interfaces;
using ahis.template.identity.Models.DTOs;
using FluentResults;

namespace ahis.template.application.Features.AccountFeatures.Queries;

public sealed class GetProfilePhotoQuery : IRequest<Result<ProfilePhotoDto>>
{}

public sealed class GetProfilePhotoQueryHandler(IAccountService account, ICurrentUserService current)
    : IRequestHandler<GetProfilePhotoQuery, Result<ProfilePhotoDto>>
{
    public Task<Result<ProfilePhotoDto>> Handle(GetProfilePhotoQuery request, CancellationToken ct)
    {
        var id = current.UserId;
        return string.IsNullOrWhiteSpace(id)
            ? Task.FromResult(Result.Fail<ProfilePhotoDto>(PhotoFailure.Forbidden.ToString()))
            : account.GetProfilePhotoAsync(id, ct);
    }
}
