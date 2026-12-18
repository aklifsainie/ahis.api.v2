namespace ahis.template.identity.Models.Entities;

public sealed class UserProfilePhoto
{
    public required string UserId { get; init; }
    public required byte[] Jpeg { get; set; }
    public DateTime UpdatedUtc { get; set; }
}
