namespace ahis.template.domain.Models.ViewModels.ApiKeyAuthenticationVM;

public sealed record ApiClientPage<T>(List<T> Data, int TotalCount, int PageNumber, int PageSize);

public sealed record ApiClientSummary(Guid Id, string ClientId, string ClientName, bool IsActive,
    string[] Permissions, int RateLimitPerMinute);

public sealed record ApiClientKeySummary(Guid Id, string KeyName, string KeyPrefix, DateTime? ExpiresAt, string Status);
