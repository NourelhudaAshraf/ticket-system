using API.Infrastructure.Settings;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;

namespace API.Infrastructure.Storage;

// Stores images on Cloudinary as "authenticated" assets (FR-114, research R21): the plain URL does
// not work, only a URL signed with our secret. The API builds those signed URLs only in responses
// for users who may see the ticket, so an image is as private as its ticket.
//
// Registered as a singleton: one Cloudinary client for the whole app, like one MongoClient.
public class CloudinaryImageStorage : IImageStorage
{
    private const string DeliveryType = "authenticated";

    private readonly Cloudinary cloudinary;

    public CloudinaryImageStorage(IOptions<CloudinaryOptions> options)
    {
        var settings = options.Value;
        cloudinary = new Cloudinary(new Account(settings.CloudName, settings.ApiKey, settings.ApiSecret));
        cloudinary.Api.Secure = true; // https links only
    }

    public async Task<StoredImage> UploadAsync(Stream content, string folder, CancellationToken cancellationToken)
    {
        var uploadParams = new ImageUploadParams
        {
            // A random name: the user's file name never becomes part of the URL.
            File = new FileDescription(Guid.NewGuid().ToString("N"), content),
            Folder = folder,
            Type = DeliveryType,
            UniqueFilename = true,
            Overwrite = false,
        };

        var result = await cloudinary.UploadAsync(uploadParams, cancellationToken);

        // The SDK reports most failures in result.Error instead of throwing.
        if (result.Error is not null)
        {
            throw new InvalidOperationException($"Cloudinary upload failed: {result.Error.Message}");
        }

        return new StoredImage(result.PublicId, result.Width, result.Height);
    }

    public async Task DeleteAsync(string publicId)
    {
        var result = await cloudinary.DestroyAsync(new DeletionParams(publicId)
        {
            Type = DeliveryType,
            ResourceType = ResourceType.Image,
        });

        if (result.Error is not null)
        {
            throw new InvalidOperationException($"Cloudinary delete failed: {result.Error.Message}");
        }
    }

    public string GetUrl(string publicId) =>
        SignedUrl().BuildUrl(publicId);

    // 320×240, cropped to fill: small enough for the gallery grid.
    public string GetThumbnailUrl(string publicId) =>
        SignedUrl().Transform(new Transformation().Width(320).Height(240).Crop("fill")).BuildUrl(publicId);

    // A fresh builder each time: Url objects keep the settings you chain onto them.
    private Url SignedUrl() =>
        cloudinary.Api.UrlImgUp.Type(DeliveryType).Signed(true).Secure(true);
}
