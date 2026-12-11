using System.Net.Http.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GalleFort.Admin.Infrastructure;
using GalleFort.Shared;
using Microsoft.EntityFrameworkCore;

namespace GalleFort.Tests;

/// <summary>The staff listing workflow and review moderation used by the WPF app.</summary>
public sealed class StaffWorkflowTests
{
    private readonly StaffCatalogue listings = new(TestDatabase.Store, TimeProvider.System);
    private readonly ReviewModeration reviews = new(TestDatabase.Store, TimeProvider.System);

    private static Listing NewAttraction(string title) => new()
    {
        Category = ListingCategory.Attraction, Title = title, Description = "Test attraction.", Address = "Test Street, Galle",
        Latitude = 6.03, Longitude = 80.22, EntryFee = 0, OpensAtMinute = 480, ClosesAtMinute = 1020
    };

    [Fact]
    public async Task Editor_drafts_and_submits_then_administrator_publishes_and_features()
    {
        var editor = await TestDatabase.SignInAsync(TestDatabase.EditorEmail, TestDatabase.EditorPassword);
        var admin = await TestDatabase.SignInAsync(TestDatabase.AdminEmail, TestDatabase.AdminPassword);

        var draft = await listings.SaveAsync(editor, NewAttraction(TestDatabase.Unique("Workflow")));
        Assert.Equal(ListingStatus.Draft, draft.Status);

        var publishByEditor = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            listings.ApplyAsync(editor, draft.Id, draft.Version, ListingAction.Publish));
        Assert.Contains("administrator", publishByEditor.Message);

        await listings.ApplyAsync(editor, draft.Id, draft.Version, ListingAction.Submit);
        var pending = await LoadAsync(draft.Id);
        Assert.Equal(ListingStatus.Pending, pending.Status);

        // Editors cannot change a listing once it has left Draft.
        await Assert.ThrowsAsync<InvalidOperationException>(() => listings.SaveAsync(editor, pending));

        await listings.ApplyAsync(admin, pending.Id, pending.Version, ListingAction.Publish);
        var published = await LoadAsync(draft.Id);
        await listings.ApplyAsync(admin, published.Id, published.Version, ListingAction.ToggleFeatured);
        var featured = await LoadAsync(draft.Id);
        Assert.True(featured.IsFeatured);

        await listings.ApplyAsync(admin, featured.Id, featured.Version, ListingAction.Hide);
        var hidden = await LoadAsync(draft.Id);
        Assert.Equal(ListingStatus.Hidden, hidden.Status);
        Assert.False(hidden.IsFeatured); // hiding clears the featured flag

        await listings.ApplyAsync(admin, hidden.Id, hidden.Version, ListingAction.ReturnToDraft);
        Assert.Equal(ListingStatus.Draft, (await LoadAsync(draft.Id)).Status);
    }

    [Fact]
    public async Task Submitting_an_incomplete_draft_explains_what_is_missing()
    {
        var editor = await TestDatabase.SignInAsync(TestDatabase.EditorEmail, TestDatabase.EditorPassword);
        var incomplete = NewAttraction(TestDatabase.Unique("Incomplete"));
        incomplete.Latitude = incomplete.Longitude = null;
        var draft = await listings.SaveAsync(editor, incomplete);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            listings.ApplyAsync(editor, draft.Id, draft.Version, ListingAction.Submit));
        Assert.Contains("coordinates", error.Message);
    }

    [Fact]
    public async Task Stale_version_is_rejected()
    {
        var admin = await TestDatabase.SignInAsync(TestDatabase.AdminEmail, TestDatabase.AdminPassword);
        var draft = await listings.SaveAsync(admin, NewAttraction(TestDatabase.Unique("Stale")));
        var staleVersion = draft.Version;
        await listings.SaveAsync(admin, draft); // someone else saves first: version changes

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            listings.ApplyAsync(admin, draft.Id, staleVersion, ListingAction.Publish));
        Assert.Contains("changed", error.Message);
    }

    [Fact]
    public async Task Invalid_input_is_rejected_with_a_readable_message()
    {
        var admin = await TestDatabase.SignInAsync(TestDatabase.AdminEmail, TestDatabase.AdminPassword);
        var bad = NewAttraction(TestDatabase.Unique("Bad"));
        bad.Latitude = 123;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => listings.SaveAsync(admin, bad));
        Assert.Contains("latitude", error.Message);
    }

    [Fact]
    public async Task Only_administrators_moderate_and_published_reviews_reach_the_public_api()
    {
        var editor = await TestDatabase.SignInAsync(TestDatabase.EditorEmail, TestDatabase.EditorPassword);
        var admin = await TestDatabase.SignInAsync(TestDatabase.AdminEmail, TestDatabase.AdminPassword);

        // A visitor posts a review through the API...
        await using var api = new ApiFactory();
        var visitor = await api.SignedInVisitorAsync();
        var comment = TestDatabase.Unique("Moderation test review");
        (await visitor.PostAsJsonAsync("/api/listings/10/reviews", new { rating = 5, comment })).EnsureSuccessStatusCode();

        // ...it appears in the WPF moderation queue as Pending...
        var queued = (await reviews.ListAsync(editor, ReviewStatus.Pending)).Single(row => row.Comment == comment);
        await Assert.ThrowsAsync<InvalidOperationException>(() => reviews.SetStatusAsync(editor, queued.Id, ReviewStatus.Published));

        // ...and once an administrator publishes it, the public detail shows it.
        await reviews.SetStatusAsync(admin, queued.Id, ReviewStatus.Published);
        var detail = await api.CreateClient().GetFromJsonAsync<ListingDetail>("/api/listings/10");
        Assert.Contains(detail!.Reviews, review => review.Comment == comment && review.Author == "Test visitor");
    }

    private static async Task<Listing> LoadAsync(int id)
    {
        await using var db = TestDatabase.Store.CreateDbContext();
        return await db.Listings.AsNoTracking().SingleAsync(row => row.Id == id);
    }
}

/// <summary>Administrator-only account management. Runs in one class so its admin-count checks do not race.</summary>
public sealed class StaffAccountTests
{
    private readonly StaffAccounts accounts = new(TestDatabase.Store, TimeProvider.System);

    [Fact]
    public async Task Account_management_rules()
    {
        var admin = await TestDatabase.SignInAsync(TestDatabase.AdminEmail, TestDatabase.AdminPassword);
        var editor = await TestDatabase.SignInAsync(TestDatabase.EditorEmail, TestDatabase.EditorPassword);

        // Editors cannot manage accounts.
        await Assert.ThrowsAsync<InvalidOperationException>(() => accounts.ListAsync(editor));

        // The only administrator cannot be demoted or disable themselves.
        await Assert.ThrowsAsync<InvalidOperationException>(() => accounts.SetDisabledAsync(admin, admin.UserId, true));
        var demote = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            accounts.SetRoleAsync(admin, admin.UserId, UserRole.Editor));
        Assert.Contains("at least one enabled administrator", demote.Message);

        // Create an editor; duplicate emails and weak passwords are refused.
        var email = $"staff-{Guid.NewGuid():N}@example.test";
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            accounts.CreateAsync(admin, new NewStaffAccount(email, "New editor", UserRole.Editor, "short")));
        await accounts.CreateAsync(admin, new NewStaffAccount(email, "New editor", UserRole.Editor, "new-editor-passphrase"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            accounts.CreateAsync(admin, new NewStaffAccount(email, "Again", UserRole.Editor, "new-editor-passphrase")));

        var created = (await accounts.ListAsync(admin)).Single(row => row.Email == Emails.Normalize(email));
        var session = await TestDatabase.SignInAsync(email, "new-editor-passphrase");

        // Disabling takes effect on the account's next action, not only at its next sign-in.
        await accounts.SetDisabledAsync(admin, created.Id, true);
        await Assert.ThrowsAsync<StaffAccessException>(() =>
            new StaffCatalogue(TestDatabase.Store, TimeProvider.System).CountsAsync(session));
        Assert.Null(await new StaffCatalogue(TestDatabase.Store, TimeProvider.System).SignInAsync(email, "new-editor-passphrase"));
    }

    [Fact]
    public async Task Disabling_a_visitor_revokes_their_api_session()
    {
        var admin = await TestDatabase.SignInAsync(TestDatabase.AdminEmail, TestDatabase.AdminPassword);
        var visitorAccounts = new VisitorAccounts(TestDatabase.Store, TimeProvider.System);
        var email = $"disable-{Guid.NewGuid():N}@example.test";
        var token = await visitorAccounts.RegisterAsync(new VisitorRegistration(email, "visitor-passphrase-123", null), default);
        Assert.NotNull(await visitorAccounts.ValidateAsync(token!.AccessToken, default));

        var row = (await accounts.ListAsync(admin)).Single(account => account.Email == Emails.Normalize(email));
        await accounts.SetDisabledAsync(admin, row.Id, true);
        Assert.Null(await visitorAccounts.ValidateAsync(token.AccessToken, default));
    }
}

/// <summary>Photo upload and removal through the shared photo service and the WPF image sanitizer.</summary>
public sealed class PhotoLibraryTests
{
    private readonly PhotoLibrary photos = new(TestDatabase.Store, new WpfImageSanitizer(), TimeProvider.System);
    private readonly StaffCatalogue listings = new(TestDatabase.Store, TimeProvider.System);

    [Fact]
    public async Task Png_upload_is_stored_as_clean_jpeg_and_removal_deletes_the_file()
    {
        var admin = await TestDatabase.SignInAsync(TestDatabase.AdminEmail, TestDatabase.AdminPassword);
        var listing = await listings.SaveAsync(admin, new Listing
        {
            Category = ListingCategory.Hotel, Title = TestDatabase.Unique("Photo hotel"), Description = "Test.", Address = "Galle"
        });

        var newVersion = await photos.AddAsync(admin, listing.Id, listing.Version,
            new PhotoUpload(SamplePng(3000, 1500), "A test courtyard", "Test photographer", "https://example.test/photo", null));
        Assert.NotEqual(listing.Version, newVersion); // gallery edits change the listing version

        var stored = Assert.Single(await photos.ListAsync(admin, listing.Id));
        var path = photos.PathOf(stored);
        var bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF }, bytes[..3]); // JPEG signature
        var decoded = BitmapDecoder.Create(new MemoryStream(bytes), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        Assert.Equal(WpfImageSanitizer.MaxEdge, decoded.PixelWidth); // long edge scaled down to 2000 px

        // The old version is now stale, so the removal must use the new one.
        await Assert.ThrowsAsync<InvalidOperationException>(() => photos.RemoveAsync(admin, stored.Id, listing.Version));
        await photos.RemoveAsync(admin, stored.Id, newVersion);
        Assert.False(File.Exists(path));
        Assert.Empty(await photos.ListAsync(admin, listing.Id));
    }

    [Fact]
    public async Task Non_images_and_missing_credits_are_rejected()
    {
        var admin = await TestDatabase.SignInAsync(TestDatabase.AdminEmail, TestDatabase.AdminPassword);
        var listing = await listings.SaveAsync(admin, new Listing
        {
            Category = ListingCategory.Hotel, Title = TestDatabase.Unique("Bad photo"), Description = "Test.", Address = "Galle"
        });

        var notImage = await Assert.ThrowsAsync<InvalidOperationException>(() => photos.AddAsync(admin, listing.Id, listing.Version,
            new PhotoUpload("<svg onload=alert(1)>"u8.ToArray(), "Alt", "Credit", null, null)));
        Assert.Contains("JPEG or PNG", notImage.Message);

        var fakeJpeg = await Assert.ThrowsAsync<InvalidOperationException>(() => photos.AddAsync(admin, listing.Id, listing.Version,
            new PhotoUpload([0xFF, 0xD8, 0xFF, 0x00, 0x01, 0x02], "Alt", "Credit", null, null)));
        Assert.Contains("could not be read", fakeJpeg.Message);

        await Assert.ThrowsAsync<InvalidOperationException>(() => photos.AddAsync(admin, listing.Id, listing.Version,
            new PhotoUpload(SamplePng(10, 10), "Alt", "", null, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => photos.AddAsync(admin, listing.Id, listing.Version,
            new PhotoUpload(SamplePng(10, 10), "Alt", "Credit", "http://insecure.example", null)));
    }

    private static byte[] SamplePng(int width, int height)
    {
        // A horizontal gradient: every row is identical, so the PNG stays small however large it is.
        var pixels = new byte[width * height * 3];
        for (var index = 0; index < pixels.Length; index++)
            pixels[index] = (byte)(index / 3 % width * 255 / width);
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Rgb24, null, pixels, width * 3);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
