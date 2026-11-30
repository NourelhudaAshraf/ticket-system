namespace API.Helpers.Attachments;

// The upload rules for images (FR-111–FR-113, research R22): at most 5 files, each 1 byte – 5 MB,
// and really a JPG or PNG. Static and DB-free; AttachmentService runs it before anything is stored.
//
// The type is decided from the file's first bytes (its "magic number"), never from the file name or
// the Content-Type the browser sends — both are easy to fake (e.g. a .exe renamed to photo.png).
public static class ImageFileRules
{
    public const int MaxFiles = 5;
    public const long MaxBytes = 5 * 1024 * 1024;

    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // "image/jpeg", "image/png", or null for anything else. ReadOnlySpan<byte> is a cheap view over
    // bytes (like a Uint8Array slice in JS) — nothing is copied.
    public static string? DetectContentType(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(JpegSignature))
        {
            return "image/jpeg";
        }

        if (header.StartsWith(PngSignature))
        {
            return "image/png";
        }

        return null;
    }

    // Every problem with the chosen files, in a form the client can show as-is. Empty = all good.
    // The count is checked first; if there are too many files the rest is not worth reading.
    public static async Task<IReadOnlyList<string>> ValidateAsync(IReadOnlyList<IFormFile> files)
    {
        if (files.Count > MaxFiles)
        {
            return ["You can attach up to 5 images."];
        }

        var messages = new List<string>();

        foreach (var file in files)
        {
            // GetFileName drops any folder path a browser might send.
            var name = Path.GetFileName(file.FileName);

            if (file.Length == 0)
            {
                messages.Add($"{name} is empty.");
                continue;
            }

            if (file.Length > MaxBytes)
            {
                messages.Add($"{name} is larger than 5 MB.");
                continue;
            }

            if (DetectContentType(await ReadHeaderAsync(file)) is null)
            {
                messages.Add($"{name} is not allowed. Only JPG and PNG images can be attached.");
            }
        }

        return messages;
    }

    // The first 8 bytes (or fewer for a tiny file) — enough for both signatures.
    public static async Task<byte[]> ReadHeaderAsync(IFormFile file)
    {
        var buffer = new byte[PngSignature.Length];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false);
        return buffer[..read];
    }
}
