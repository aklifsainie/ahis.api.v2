using ahis.template.application.Interfaces.Services;
using ahis.template.application.Shared.Mediator;
using ahis.template.identity.Interfaces;
using ahis.template.identity.Models.DTOs;
using FluentResults;

namespace ahis.template.application.Features.AccountFeatures.Commands;

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed class SaveProfilePhotoCommand : IRequest<Result<ProfilePhotoDto>>
{
    public required string ImageBase64 { get; init; }
}

public sealed class SaveProfilePhotoCommandHandler(IAccountService account, ICurrentUserService current)
    : IRequestHandler<SaveProfilePhotoCommand, Result<ProfilePhotoDto>>
{
    public Task<Result<ProfilePhotoDto>> Handle(SaveProfilePhotoCommand request, CancellationToken ct)
    {
        var id = current.UserId;
        return string.IsNullOrWhiteSpace(id)
            ? Task.FromResult(Result.Fail<ProfilePhotoDto>(PhotoFailure.Forbidden.ToString()))
            : account.SaveProfilePhotoAsync(id, request.ImageBase64, ct);
    }
}
