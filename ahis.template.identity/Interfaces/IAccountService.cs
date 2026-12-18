using ahis.template.identity.Models.DTOs;
using ahis.template.identity.Models.Entities;
using ahis.template.identity.Services;
using FluentResults;
using System.Threading;

namespace ahis.template.identity.Interfaces
{
    public interface IAccountService
    {
        Task<Result<ProfilePhotoDto>> GetProfilePhotoAsync(string userId, CancellationToken ct);
        Task<Result<ProfilePhotoDto>> SaveProfilePhotoAsync(string userId, string imageBase64, CancellationToken ct);
        Task<Result<string>> RegisterAsync(string email, string userName, string callbackBaseUrl);
        Task<Result> SendEmailConfirmationAsync(ApplicationUser user, string callbackBaseUrl);
        Task<Result> ConfirmEmailAsync(string userId, string encodedToken, CancellationToken cancellationToken);
        Task<Result> SetPasswordFirstTimeAsync(string userId, string token, string password, CancellationToken cancellationToken);
        Task<Result<ProfileUpdateDto>> UpdateProfileAsync(string userId, ProfileUpdateDto dto);
        Task<Result<AuthenticatorSetupDto>> GenerateAuthenticatorSetupAsync(string userId);
        Task<Result<IEnumerable<string>>> EnableAuthenticatorAsync(string userId, string verificationCode);
        Task<Result> DisableAuthenticatorAsync(string userId);
        Task<Result> ChangePasswordAsync(string userId, string currentPassword, string newPassword, CancellationToken cancellationToken);
        Task<Result<string>> ReauthenticateAsync(string userId, string password, string? twoFactorCode, CancellationToken cancellationToken);
        Task<Result> RevokeAllSessionsAsync(string userId, string stepUpProof, CancellationToken cancellationToken);
        Task<Result<bool>> RevokeAdminUserSessionsAsync(
            string actorUserId,
            string targetUserId,
            string? stepUpProof,
            CancellationToken cancellationToken);
        Task<Result<AdminUserUnlockOutcome>> UnlockAdminUserAsync(
            string actorUserId,
            string targetUserId,
            string? stepUpProof,
            CancellationToken cancellationToken);
        Task<Result<AdminUserControlOutcome>> DisableAdminUserAsync(string actorUserId, string targetUserId, string? stepUpProof, CancellationToken cancellationToken);
        Task<Result<AdminUserControlOutcome>> EnableAdminUserAsync(string actorUserId, string targetUserId, string? stepUpProof, CancellationToken cancellationToken);
        Task<Result<AdminUserControlOutcome>> ResetAdminUserMfaAsync(string actorUserId, string targetUserId, string? stepUpProof, CancellationToken cancellationToken);
        Task<Result<AdminUserControlOutcome>> RequireAdminUserPasswordResetAsync(string actorUserId, string targetUserId, string? stepUpProof, CancellationToken cancellationToken);
        Task<Result> RevokeSessionAsync(
            string userId,
            Guid sessionPublicId,
            Guid? currentSessionId,
            string? stepUpProof,
            CancellationToken cancellationToken);
        Task<Result<(IReadOnlyList<ActiveSessionDto> Sessions, int TotalCount)>> GetActiveSessionsAsync(
            string userId,
            Guid? currentSessionId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken);
        Task<Result<SecuritySummaryDto>> GetSecuritySummaryAsync(string userId, CancellationToken cancellationToken);
        Task<Result<AdminUserSecurityStateDto>> GetAdminUserSecurityStateAsync(string userId, CancellationToken cancellationToken);
        Task<Result<IEnumerable<string>>> RegenerateRecoveryCodesAsync(
            string userId,
            string stepUpProof,
            CancellationToken cancellationToken);
        Task<Result> ResetAuthenticatorAsync(string userId, string stepUpProof, CancellationToken cancellationToken);
        Task<Result> RequestEmailChangeAsync(string userId, string newEmail, string callbackBaseUrl, string stepUpProof, CancellationToken cancellationToken);
        Task<Result> ConfirmEmailChangeAsync(string userId, string newEmail, string token, CancellationToken cancellationToken);
        Task<Result> DeactivateAsync(string userId, bool confirmation, string stepUpProof, CancellationToken cancellationToken);
        Task<Result> ResendConfirmationEmailAsync(string email, string callbackBaseUrl, CancellationToken cancellationToken);
        Task<Result<AccountMeDto>> GetMyAccountAsync(string userId, CancellationToken cancellationToken);
    }

    public enum AdminUserUnlockOutcome
    {
        TargetNotFound,
        AlreadyUnlocked,
        Unlocked
    }

    public enum AdminUserControlOutcome { TargetNotFound, Changed, AlreadyInRequestedState }
}
