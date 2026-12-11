using Microsoft.EntityFrameworkCore;

namespace GalleFort.Shared;

public sealed record PhotoRow(int Id, string StorageName, string AltText, string Credit, string SourceUrl,
    string LicenseUrl, int DisplayOrder);

public sealed record PhotoUpload(byte[] Content, string AltText, string Credit, string? SourceUrl, string? LicenseUrl);

/// <summary>
/// Decodes an uploaded JPEG or PNG and re-encodes it as a JPEG with bounded dimensions and no
/// metadata (EXIF, GPS). The WPF app implements this with System.Windows.Media.Imaging.
/// Throws <see cref="InvalidDataException"/> for files it cannot safely decode.
/// </summary>
public interface IImageSanitizer
{
    byte[] ToSafeJpeg(byte[] original);
}

/// <summary>Staff gallery management: list, add and remove photos of a listing.</summary>
public interface IPhotoLibrary
{
    Task<IReadOnlyList<PhotoRow>> ListAsync(StaffSession session, int listingId);
    string PathOf(PhotoRow photo);

    /// <summary>Adds a photo and returns the listing's new version token.</summary>
    Task<Guid> AddAsync(StaffSession session, int listingId, Guid listingVersion, PhotoUpload upload);

    /// <summary>Removes a photo and returns the listing's new version token.</summary>
    Task<Guid> RemoveAsync(StaffSession session, int photoId, Guid listingVersion);
}

public sealed class PhotoLibrary(DataStore store, IImageSanitizer sanitizer, TimeProvider clock) : IPhotoLibrary
{
    public const int MaxUploadBytes = 5 * 1024 * 1024;
    public const int MaxPhotosPerListing = 10;
    public const int MaxTextLength = 200;

    public async Task<IReadOnlyList<PhotoRow>> ListAsync(StaffSession session, int listingId)
    {
        await using var db = await store.CreateDbContextAsync();
        await StaffGuard.RequireStaffAsync(db, session);
        return await db.Photos.AsNoTracking().Where(photo => photo.ListingId == listingId)
            .OrderBy(photo => photo.DisplayOrder).ThenBy(photo => photo.Id)
            .Select(photo => new PhotoRow(photo.Id, photo.StorageName, photo.AltText, photo.Credit, photo.SourceUrl,
                photo.LicenseUrl, photo.DisplayOrder))
            .ToListAsync();
    }

    public string PathOf(PhotoRow photo) => Path.Combine(store.MediaDirectory, Path.GetFileName(photo.StorageName));

    public async Task<Guid> AddAsync(StaffSession session, int listingId, Guid listingVersion, PhotoUpload upload)
    {
        var altText = upload.AltText.Trim();
        var credit = upload.Credit.Trim();
        if (altText.Length is < 1 or > MaxTextLength)
            throw new InvalidOperationException($"Describe the photo in alt text of 1 to {MaxTextLength} characters.");
        if (credit.Length is < 1 or > MaxTextLength)
            throw new InvalidOperationException($"Enter a photo credit of 1 to {MaxTextLength} characters.");
        var sourceUrl = HttpsUrlOrEmpty(upload.SourceUrl, "source");
        var licenseUrl = HttpsUrlOrEmpty(upload.LicenseUrl, "licence");
        if (upload.Content.Length is 0 or > MaxUploadBytes)
            throw new InvalidOperationException("Choose a JPEG or PNG file of up to 5 MB.");
        if (!LooksLikeJpegOrPng(upload.Content))
            throw new InvalidOperationException("Choose a JPEG or PNG image. Other file types are not accepted.");

        byte[] jpeg;
        try
        {
            jpeg = await Task.Run(() => sanitizer.ToSafeJpeg(upload.Content));
        }
        catch (InvalidDataException error)
        {
            throw new InvalidOperationException(error.Message);
        }

        await using var db = await store.CreateDbContextAsync();
        var user = await StaffGuard.RequireStaffAsync(db, session);
        var listing = await StaffGuard.LoadListingAsync(db, listingId, listingVersion);
        StaffGuard.RequireCanEdit(user, listing);
        var existing = await db.Photos.Where(photo => photo.ListingId == listingId).Select(photo => photo.DisplayOrder).ToListAsync();
        if (existing.Count >= MaxPhotosPerListing)
            throw new InvalidOperationException($"A listing can have at most {MaxPhotosPerListing} photos. Remove one first.");

        // Write the file under a random name first; the database row only points at a finished file.
        var storageName = Guid.NewGuid().ToString("N") + ".jpg";
        var finalPath = Path.Combine(store.MediaDirectory, storageName);
        var stagingPath = finalPath + ".uploading";
        await File.WriteAllBytesAsync(stagingPath, jpeg);
        File.Move(stagingPath, finalPath);
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var photo = new Photo
            {
                ListingId = listingId, StorageName = storageName, AltText = altText, Credit = credit,
                SourceUrl = sourceUrl, LicenseUrl = licenseUrl,
                DisplayOrder = existing.Count == 0 ? 0 : existing.Max() + 1
            };
            db.Photos.Add(photo);
            listing.Version = Guid.NewGuid();
            await db.SaveChangesAsync();
            StaffGuard.Audit(db, clock, user, "Photo", photo.Id, listingId, "AddPhoto");
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return listing.Version;
        }
        catch
        {
            TryDelete(finalPath); // no database row refers to the file
            throw;
        }
    }

    public async Task<Guid> RemoveAsync(StaffSession session, int photoId, Guid listingVersion)
    {
        await using var db = await store.CreateDbContextAsync();
        var user = await StaffGuard.RequireStaffAsync(db, session);
        var photo = await db.Photos.SingleOrDefaultAsync(row => row.Id == photoId)
            ?? throw new InvalidOperationException("This photo was already removed. Refresh the gallery.");
        var listing = await StaffGuard.LoadListingAsync(db, photo.ListingId, listingVersion);
        StaffGuard.RequireCanEdit(user, listing);

        db.Photos.Remove(photo);
        listing.Version = Guid.NewGuid();
        StaffGuard.Audit(db, clock, user, "Photo", photo.Id, listing.Id, "RemovePhoto");
        await db.SaveChangesAsync();

        // Delete the file only after the row is gone, so the API never serves a row without a file.
        TryDelete(Path.Combine(store.MediaDirectory, Path.GetFileName(photo.StorageName)));
        return listing.Version;
    }

    private static bool LooksLikeJpegOrPng(byte[] content) =>
        content is [0xFF, 0xD8, 0xFF, ..] or [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..];

    private static string HttpsUrlOrEmpty(string? text, string name)
    {
        var value = text?.Trim() ?? "";
        if (value.Length == 0)
            return "";
        if (value.Length > 500 || !Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException($"Enter the {name} link as a full https:// address, or leave it empty.");
        return uri.AbsoluteUri;
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { /* an orphaned file is harmless; it is never served without a row */ }
        catch (UnauthorizedAccessException) { }
    }
}
