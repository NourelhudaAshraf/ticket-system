namespace API.Infrastructure.Storage;

// What a stored image gives back: its id in the storage, and its pixel size.
public record StoredImage(string PublicId, int Width, int Height);

// "Something that stores images" — like IEmailSender, the app depends on this interface, not on
// Cloudinary itself, so Program.cs can swap the provider (or a fake in tests) without touching
// the services that use it.
public interface IImageStorage
{
    // Stores the image privately in the given folder (e.g. "tickets/{ticketId}").
    Task<StoredImage> UploadAsync(Stream content, string folder, CancellationToken cancellationToken);

    Task DeleteAsync(string publicId);

    // Signed links. Building them is pure computation (no network call), so they are made per response.
    string GetUrl(string publicId);

    string GetThumbnailUrl(string publicId);
}
