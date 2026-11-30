using API.Helpers.Attachments;
using API.Infrastructure.Storage;
using API.Models.Entities;
using API.Services.Common;

namespace API.Services.Attachments;

// Checks and stores the images of one post (a new ticket, a comment or a re-open reason).
// "All images stored, or none" (FR-116, research R21): if one upload fails, the ones already
// stored are deleted again, so a post never ends up with half its images.
// A service because it calls external storage; the pure rules live in Helpers/Attachments.
public class AttachmentService(IImageStorage storage, TimeProvider time, ILogger<AttachmentService> logger)
{
    private const int MaxFileNameLength = 255;

    public async Task<List<Attachment>> SaveAsync(
        IReadOnlyList<IFormFile> files, string folder, string uploaderId, CancellationToken cancellationToken)
    {
        if (files.Count == 0)
        {
            return [];
        }

        // Everything is checked before the first upload, so a bad file never leaves a stored image behind.
        var problems = await ImageFileRules.ValidateAsync(files);
        if (problems.Count > 0)
        {
            throw AppException.ImagesInvalid(problems);
        }

        var saved = new List<Attachment>();

        try
        {
            // One at a time (not in parallel): simpler to clean up, and at most 5 files anyway.
            foreach (var file in files)
            {
                // Already checked above, so this is never null here.
                var contentType = ImageFileRules.DetectContentType(await ImageFileRules.ReadHeaderAsync(file))!;

                await using var stream = file.OpenReadStream();
                var stored = await storage.UploadAsync(stream, folder, cancellationToken);

                saved.Add(new Attachment
                {
                    PublicId = stored.PublicId,
                    FileName = TrimFileName(file.FileName),
                    ContentType = contentType,
                    SizeBytes = file.Length,
                    Width = stored.Width,
                    Height = stored.Height,
                    UploadedById = uploaderId,
                    UploadedAt = time.GetUtcNow().UtcDateTime,
                });
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Image upload to {Folder} failed after {Count} stored images; removing them",
                folder, saved.Count);
            await DeleteAsync(saved);
            throw AppException.UploadFailed();
        }

        return saved;
    }

    // Best effort: used to undo uploads when the post itself could not be saved. A failure is logged
    // (with the public id only, never a URL) and the next image is still tried.
    public async Task DeleteAsync(IEnumerable<Attachment> attachments)
    {
        foreach (var attachment in attachments)
        {
            try
            {
                await storage.DeleteAsync(attachment.PublicId);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not delete stored image {PublicId}", attachment.PublicId);
            }
        }
    }

    private static string TrimFileName(string fileName)
    {
        var name = Path.GetFileName(fileName).Trim();
        return name.Length <= MaxFileNameLength ? name : name[..MaxFileNameLength];
    }
}
