namespace API.Infrastructure.Settings;

// Settings for storing images on Cloudinary ("Cloudinary" configuration section). In development
// these come from user secrets (Cloudinary:CloudName, Cloudinary:ApiKey, Cloudinary:ApiSecret) —
// never from source code. The secret stays on the server; the browser only ever gets signed URLs.
public class CloudinaryOptions
{
    public const string SectionName = "Cloudinary";

    // The account name shown on the Cloudinary dashboard (part of every image URL).
    public string CloudName { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    // Signs uploads and image URLs. Never sent to the client.
    public string ApiSecret { get; set; } = string.Empty;
}
