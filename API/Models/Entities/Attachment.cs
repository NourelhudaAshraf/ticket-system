using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace API.Models.Entities;

// One image attached to a ticket's description or to a comment. It is embedded in that document
// (no [BsonId], no collection of its own) because it is never looked up alone — like a sub-document
// in a Mongoose schema. The image URL is not stored: a signed URL is built for each response
// (research R21), so a URL copied out of the app cannot be reused once it is not handed out anymore.
public class Attachment
{
    // Cloudinary's id for the image (folder + generated name). Never sent to the client.
    public string PublicId { get; set; } = string.Empty;

    // The original file name, trimmed, max 255 chars.
    public string FileName { get; set; } = string.Empty;

    // "image/jpeg" or "image/png", decided from the file's bytes, not its name.
    public string ContentType { get; set; } = string.Empty;

    // 1 … 5,242,880 (5 MB).
    public long SizeBytes { get; set; }

    // Pixel size reported by Cloudinary; the client uses it to reserve space before the image loads.
    public int Width { get; set; }
    public int Height { get; set; }

    [BsonRepresentation(BsonType.ObjectId)]
    public string UploadedById { get; set; } = string.Empty;

    // UTC.
    public DateTime UploadedAt { get; set; }
}
