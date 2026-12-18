namespace ahis.template.identity.Models.DTOs;

public sealed record ProfilePhotoDto(string? PhotoBase64);
public enum PhotoFailure { Forbidden, TooLarge, InvalidImage, Unavailable }
