namespace ahis.template.identity.Models.DTOs;

public sealed record DirectoryCardDto(string UserId, string? Username, string? Email, string? PhotoBase64);
public sealed record DirectoryProfileDto(string UserId, string? DisplayName, string? PhoneNumber,
    bool EmailConfirmed, bool PhoneNumberConfirmed);
