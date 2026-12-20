using ahis.template.application.Features.ApiKeyAuthenticationFeatures.Commands;
using ahis.template.application.Interfaces.Services;
using ahis.template.domain.Models.Entities.ApiKey;
using ahis.template.domain.Models.ViewModels.ApiKeyAuthenticationVM;
using ahis.template.infrastructure.ApiClientAuthentication;
using ahis.template.infrastructure.Contexts;
using ahis.template.domain.Enums;
using ahis.template.domain.Models.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ahis.template.infrastructure.Services
{
    public class ApiClientService : IApiClientService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ICurrentUserService _currentUser;

        private readonly TimeProvider _clock;

        public ApiClientService(ApplicationDbContext dbContext, ICurrentUserService currentUser, TimeProvider clock)
        {
            _dbContext = dbContext;
            _currentUser = currentUser;
            _clock = clock;
        }

        public async Task<ApiClientPage<ApiClientSummary>> GetClientsAsync(
            string? search, int pageNumber, int pageSize, CancellationToken cancellationToken)
        {
            var clients = _dbContext.ApiClients.AsNoTracking();
            if (!string.IsNullOrEmpty(search))
            {
                const string collation = "Latin1_General_100_CI_AS";
                var pattern = "%" + search.Replace("!", "!!").Replace("%", "!%")
                    .Replace("_", "!_").Replace("[", "![") + "%";
                clients = clients.Where(c =>
                    EF.Functions.Like(EF.Functions.Collate(c.ClientName, collation), pattern, "!") ||
                    EF.Functions.Like(EF.Functions.Collate(c.ClientId, collation), pattern, "!"));
            }

            var total = await clients.CountAsync(cancellationToken);
            var offset = (pageNumber - 1L) * pageSize;
            if (offset >= total) return new([], total, pageNumber, pageSize);

            var data = await clients.OrderBy(c => c.ClientName).ThenBy(c => c.Id)
                .Skip((int)offset).Take(pageSize)
                .Select(c => new ApiClientSummary(c.Id, c.ClientId, c.ClientName, c.IsActive,
                    c.Permissions.Select(p => p.PermissionCode).OrderBy(code => code).ToArray(), c.RateLimitPerMinute))
                .ToListAsync(cancellationToken);
            return new(data, total, pageNumber, pageSize);
        }

        public async Task<ApiClientPage<ApiClientKeySummary>?> GetKeysAsync(
            Guid apiClientId, int pageNumber, int pageSize, CancellationToken cancellationToken)
        {
            if (!await _dbContext.ApiClients.AsNoTracking().AnyAsync(c => c.Id == apiClientId, cancellationToken))
                return null;

            var keys = _dbContext.ApiClientKey.AsNoTracking().Where(k => k.ApiClientId == apiClientId);
            var total = await keys.CountAsync(cancellationToken);
            var offset = (pageNumber - 1L) * pageSize;
            if (offset >= total) return new([], total, pageNumber, pageSize);

            var now = _clock.GetUtcNow().UtcDateTime;
            var data = await keys.OrderByDescending(k => k.CreatedAt).ThenBy(k => k.Id)
                .Skip((int)offset).Take(pageSize)
                .Select(k => new ApiClientKeySummary(k.Id, k.KeyName, k.KeyPrefix,
                    k.ExpiresAt.HasValue ? DateTime.SpecifyKind(k.ExpiresAt.Value, DateTimeKind.Utc) : null,
                    !k.IsActive || k.RevokedAt.HasValue ? "Revoked" :
                        k.ExpiresAt <= now ? "Expired" : "Active"))
                .ToListAsync(cancellationToken);
            return new(data, total, pageNumber, pageSize);
        }

        public async Task<CreateApiClientResponseVM> CreateClientAsync(CreateApiClientCommand command, string createdBy, CancellationToken cancellationToken = default)
        {
            RequireActor(createdBy);
            var normalizedClientId = NormalizeClientId(command.ClientId);

            var clientExists = await _dbContext.ApiClients.AnyAsync(x => x.ClientId == normalizedClientId, cancellationToken);

            if (clientExists)
            {
                throw new InvalidOperationException($"API client '{normalizedClientId}' already exists.");
            }

            if (command.KeyExpiresAt.HasValue && command.KeyExpiresAt.Value <= DateTime.UtcNow)
            {
                throw new ArgumentException("The key expiry date must be in the future.", nameof(command.KeyExpiresAt));
            }

            if (command.RateLimitPerMinute is < 1 or > 10000)
                throw new ArgumentException("The API client rate limit must be between 1 and 10000.", nameof(command.RateLimitPerMinute));

            var generatedKey = ApiKeyGenerator.Generate();
            var utcNow = DateTime.UtcNow;
            var apiClient = new ApiClient
            {
                Id = Guid.NewGuid(),
                ClientId = normalizedClientId,
                ClientName = command.ClientName.Trim(),
                Description = command.Description?.Trim(),
                ContactName = command.ContactName?.Trim(),
                ContactEmail = command.ContactEmail?.Trim(),
                IsActive = true,
                RateLimitPerMinute = command.RateLimitPerMinute,
                CreatedAt = utcNow,
                CreatedBy = createdBy
            };

            var apiClientKey = new ApiClientKey
            {
                Id = Guid.NewGuid(),
                ApiClientId = apiClient.Id,
                KeyName = command.InitialKeyName.Trim(),
                KeyPrefix = generatedKey.KeyPrefix,
                KeyHash = generatedKey.KeyHash,
                IsActive = true,
                CreatedAt = utcNow,
                CreatedBy = createdBy,
                ExpiresAt = command.KeyExpiresAt
            };

            apiClient.Keys.Add(apiClientKey);

            var permissions = command.Permissions
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim().ToLowerInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            foreach (var permission in permissions)
            {
                apiClient.Permissions.Add(
                    new ApiClientPermission
                    {
                        Id = Guid.NewGuid(),
                        ApiClientId = apiClient.Id,
                        PermissionCode = permission,
                        CreatedAt = utcNow,
                        CreatedBy = createdBy
                    }
                );
            }

            _dbContext.ApiClients.Add(apiClient);
            AddAudit(AuditActionEnum.Create, "ApiClient", apiClient.Id, createdBy, "client-created");
            AddAudit(AuditActionEnum.Create, "ApiClientKey", apiClientKey.Id, createdBy, "initial-key-created");

            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateApiClientResponseVM
            {
                Id = apiClient.Id,
                ClientId = apiClient.ClientId,
                ClientName = apiClient.ClientName,
                KeyName = apiClientKey.KeyName,
                KeyPrefix = apiClientKey.KeyPrefix,

                /*
                 * This is the only place where the raw key
                 * is returned.
                 */
                ApiKey = generatedKey.RawKey,

                KeyExpiresAt = apiClientKey.ExpiresAt,
                Permissions = permissions
            };
        }

        public async Task<CreateApiClientKeyResponseVM> CreateKeyAsync(Guid apiClientId, CreateApiClientKeyCommand command, string createdBy, CancellationToken cancellationToken = default)
        {
            RequireActor(createdBy);
            var apiClient = await _dbContext.ApiClients.FirstOrDefaultAsync(x => x.Id == apiClientId, cancellationToken) ?? throw new KeyNotFoundException("API client was not found.");

            if (!apiClient.IsActive)
            {
                throw new InvalidOperationException("Cannot create a key for an inactive API client.");
            }

            if (command.ExpiresAt.HasValue && command.ExpiresAt.Value <= DateTime.UtcNow)
            {
                throw new ArgumentException("The key expiry date must be in the future.", nameof(command.ExpiresAt));
            }

            var generatedKey = ApiKeyGenerator.Generate();
            var apiClientKey = new ApiClientKey
            {
                Id = Guid.NewGuid(),
                ApiClientId = apiClient.Id,
                KeyName = command.KeyName.Trim(),
                KeyPrefix = generatedKey.KeyPrefix,
                KeyHash = generatedKey.KeyHash,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = createdBy,
                ExpiresAt = command.ExpiresAt
            };

            _dbContext.ApiClientKey.Add(apiClientKey);
            AddAudit(AuditActionEnum.Create, "ApiClientKey", apiClientKey.Id, createdBy, "key-created");

            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateApiClientKeyResponseVM
            {
                KeyId = apiClientKey.Id,
                ApiClientId = apiClient.Id,
                KeyName = apiClientKey.KeyName,
                KeyPrefix = apiClientKey.KeyPrefix,
                ApiKey = generatedKey.RawKey,
                ExpiresAt = apiClientKey.ExpiresAt
            };
        }

        public async Task RevokeKeyAsync(Guid apiClientId, Guid keyId, string reason, string revokedBy, CancellationToken cancellationToken = default)
        {
            RequireActor(revokedBy);
            var apiClientKey = await _dbContext.ApiClientKey.FirstOrDefaultAsync(x => x.Id == keyId && x.ApiClientId == apiClientId, cancellationToken) ?? throw new KeyNotFoundException("API client key was not found.");

            if (!apiClientKey.IsActive || apiClientKey.RevokedAt.HasValue)
            {
                return;
            }

            apiClientKey.IsActive = false;
            apiClientKey.RevokedAt = DateTime.UtcNow;
            apiClientKey.RevokedBy = revokedBy;
            apiClientKey.RevocationReason = reason.Trim();
            AddAudit(AuditActionEnum.StatusChange, "ApiClientKey", apiClientKey.Id, revokedBy, "key-revoked");

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        public async Task DeactivateClientAsync(Guid apiClientId, string reason, string deactivatedBy, CancellationToken cancellationToken = default)
        {
            RequireActor(deactivatedBy);
            var apiClient = await _dbContext.ApiClients.Include(x => x.Keys).FirstOrDefaultAsync(x => x.Id == apiClientId, cancellationToken) ?? throw new KeyNotFoundException("API client was not found.");

            var utcNow = DateTime.UtcNow;

            apiClient.IsActive = false;
            apiClient.DeactivatedAt = utcNow;
            apiClient.DeactivationReason = reason.Trim();
            apiClient.UpdatedAt = utcNow;
            apiClient.UpdatedBy = deactivatedBy;

            /*
             * Deactivate all keys belonging to the client.
             */
            var revokedKeyCount = 0;
            foreach (var key in apiClient.Keys.Where(x => x.IsActive))
            {
                key.IsActive = false;
                key.RevokedAt = utcNow;
                key.RevokedBy = deactivatedBy;
                key.RevocationReason = "API client was deactivated.";
                revokedKeyCount++;
            }

            AddAudit(AuditActionEnum.StatusChange, "ApiClient", apiClient.Id, deactivatedBy,
                $"client-deactivated;revoked-key-count={revokedKeyCount}");

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        private static string NormalizeClientId(string clientId)
        {
            if (string.IsNullOrWhiteSpace(clientId))
            {
                throw new ArgumentException("Client ID is required.", nameof(clientId));
            }

            return clientId.Trim().ToLowerInvariant().Replace(' ', '-');
        }

        private void AddAudit(AuditActionEnum action, string entityName, Guid entityId, string actorUserId, string operation)
        {
            _dbContext.AuditLog.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = actorUserId,
                EntityName = entityName,
                EntityId = entityId.ToString(),
                Action = action,
                TimestampUtc = DateTime.UtcNow,
                Metadata = operation,
                CorrelationId = _currentUser.CorrelationId
            });
        }

        private static void RequireActor(string actorUserId)
        {
            if (string.IsNullOrWhiteSpace(actorUserId))
                throw new InvalidOperationException("An authenticated administrator is required.");
        }
    }
}
