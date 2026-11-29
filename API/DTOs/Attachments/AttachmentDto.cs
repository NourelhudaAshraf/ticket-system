namespace API.DTOs.Attachments;

// One image as the client sees it. Url and ThumbnailUrl are signed Cloudinary links, built only for
// users who may view the ticket (FR-114). The Cloudinary public id and the secret are never included.
public record AttachmentDto(
    string FileName,
    string ContentType,
    long SizeBytes,
    int Width,
    int Height,
    string Url,
    string ThumbnailUrl);
