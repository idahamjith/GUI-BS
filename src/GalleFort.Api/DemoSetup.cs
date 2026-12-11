using System.Security.Cryptography;
using GalleFort.Shared;
using Microsoft.EntityFrameworkCore;

namespace GalleFort.Api;

/// <summary>
/// Repeatable setup task (<c>--setup</c>): applies migrations and inserts sample data keyed by stable
/// IDs and emails. Rows that already exist are left alone, so staff edits survive a re-run. For a
/// clean demo dataset, delete the data folder and run setup again.
///
/// Attractions are real Galle landmarks (approximate coordinates). Hotels and restaurants are fictional
/// sample businesses, as the brief allows. Opening hours and fees are sample values.
/// </summary>
internal static class DemoSetup
{
    internal static async Task RunAsync(DataStore store)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(store.DatabasePath)!);
        Directory.CreateDirectory(store.MediaDirectory);
        await using var db = new AppDbContext(store.Options(allowCreate: true));
        await db.Database.MigrateAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();

        foreach (var listing in SampleListings())
        {
            if (await db.Listings.AnyAsync(row => row.Id == listing.Id))
                continue;
            listing.SearchTitle = listing.Title.ToUpperInvariant();
            db.Listings.Add(listing);
        }

        // Staff and visitor demo accounts are created only when their password is supplied, so no
        // credential is ever stored in the repository.
        await AddAccountAsync(db, "admin@example.test", "Demo administrator", "GALLEFORT_DEMO_ADMIN_PASSWORD", UserRole.Administrator);
        await AddAccountAsync(db, "editor@example.test", "Demo editor", "GALLEFORT_DEMO_EDITOR_PASSWORD", UserRole.Editor);
        await AddAccountAsync(db, "visitor@example.test", "Demo visitor", "GALLEFORT_DEMO_VISITOR_PASSWORD", UserRole.Visitor);
        await db.SaveChangesAsync();

        await AddSampleReviewsAsync(db);
        await AddSampleEnquiriesAsync(db);
        await AddLighthousePhotoAsync(db, store);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static Listing[] SampleListings() =>
    [
        // Attractions (real places named in the project brief)
        Attraction(1, "Galle Lighthouse", "Walk the coastal ramparts to the white lighthouse at the southeastern edge of the Fort.",
            "Point Utrecht Bastion, Galle Fort", 6.0242, 80.2194, fee: 0, opens: 360, closes: 1140, featured: true),
        Attraction(4, "Old Gate Walk", "Explore the stone entrance near the harbour and continue into the Fort's streets.",
            "Queen Street, Galle Fort", 6.0285, 80.2185, fee: 0, opens: 360, closes: 1200),
        Attraction(5, "Dutch Reformed Church", "An 18th-century church with gravestones set into its floor. Visitors are asked to dress modestly.",
            "Church Street, Galle Fort", 6.0272, 80.2170, fee: 0, opens: 540, closes: 1020, featured: true),
        Attraction(6, "National Maritime Museum", "Ship models, trade history and marine life displays inside an old Dutch warehouse. Sample fee shown.",
            "Queen Street, Galle Fort", 6.0294, 80.2186, fee: 1500, opens: 540, closes: 1020),
        Attraction(7, "Fort Ramparts and Flag Rock", "Follow the 17th-century walls to Flag Rock for sea views and the evening sunset.",
            "Rampart Street, Galle Fort", 6.0236, 80.2158, fee: 0, opens: 360, closes: 1140),
        Attraction(8, "Unawatuna Beach", "A sheltered bay east of Galle with calm water for swimming between November and April.",
            "Unawatuna, 6 km east of Galle Fort", 6.0098, 80.2494, fee: 0, opens: 360, closes: 1140),
        Attraction(9, "Jungle Beach", "A small cove below Rumassala hill, reached by a short forest path. Good for snorkelling.",
            "Rumassala, Unawatuna", 6.0187, 80.2393, fee: 0, opens: 420, closes: 1080),
        Attraction(10, "Galle Harbour", "The working port where cruise tenders and yachts arrive, with views back to the Fort walls.",
            "Galle Harbour, Galle", 6.0333, 80.2229, fee: 0, opens: 360, closes: 1080),

        // Hotels and stays (fictional sample businesses)
        Hotel(2, "Rampart Courtyard Stay", "A sample guesthouse with a shaded courtyard, within walking distance of the western ramparts.",
            "Parawa Street, Galle Fort", 6.0277, 80.2157, 11500, 19500, stars: 3, "Wi-Fi, breakfast, air conditioning", featured: true),
        Hotel(11, "Lighthouse Lane Villa", "A sample four-room villa with a plunge pool, two minutes from the lighthouse.",
            "Lighthouse Street, Galle Fort", 6.0250, 80.2185, 32000, 48000, stars: 4, "Plunge pool, Wi-Fi, breakfast, sea view, air conditioning"),
        Hotel(12, "Church Street Guest House", "A sample family-run guest house with simple rooms and a rooftop breakfast terrace.",
            "Church Street, Galle Fort", 6.0266, 80.2166, 6500, 9000, stars: 2, "Wi-Fi, fan rooms, breakfast on request"),
        Hotel(13, "Unawatuna Palm Villa", "A sample garden villa a short walk from Unawatuna Beach, for longer beach stays.",
            "Yaddehimulla Road, Unawatuna", 6.0106, 80.2478, 24000, 36000, stars: 4, "Pool, garden, beach access, Wi-Fi"),
        new() { Id = 19, Title = "Sea Street Homestay", Category = ListingCategory.Hotel, Status = ListingStatus.Draft,
            Description = "Draft created by an editor. Coordinates and photos still to be added.",
            Address = "Sea Street, Galle Fort", MinPrice = 5000, MaxPrice = 7500, HotelStars = 2 },

        // Food and drink (fictional sample businesses). Hours exercise the "open now" filter,
        // including an overnight interval; diet tags exercise the vegetarian, vegan and halal filters.
        Food(3, "Pedlar Street Kitchen", "A sample café for a rice-and-curry lunch and a cool drink after a walk through the Fort.",
            "Pedlar Street, Galle Fort", 6.0268, 80.2175, 1500, 4000, "Sri Lankan", "Pumpkin curry, hoppers, lime soda",
            "vegetarian,vegan", opens: 660, closes: 1260, featured: true),
        Food(14, "Leyn Baan Street Grill", "A sample halal grill known for biryani and kottu, busy in the evenings.",
            "Leyn Baan Street, Galle Fort", 6.0279, 80.2165, 1200, 3500, "Sri Lankan Muslim", "Chicken biryani, mutton kottu, watalappan",
            "halal", opens: 600, closes: 1350),
        Food(15, "Rampart Sunset Café", "A sample vegetarian café on the walls, good for breakfast and an early sunset drink.",
            "Rampart Street, Galle Fort", 6.0240, 80.2165, 900, 2500, "Café", "Iced coffee, coconut roti, fruit salad",
            "vegetarian", opens: 420, closes: 1080),
        Food(16, "Night Market Kottu Cart", "A sample street-food stall that opens in the evening and serves until after midnight.",
            "Near the Old Gate, Galle", 6.0310, 80.2165, 500, 1500, "Street food", "Vegetable kottu, isso vadai, ginger beer",
            "vegetarian", opens: 1080, closes: 60),
        Food(17, "Unawatuna Seafood Shack", "A sample beachfront restaurant serving the day's catch, grilled to order.",
            "Beach Road, Unawatuna", 6.0100, 80.2488, 2500, 7000, "Seafood", "Grilled fish, devilled prawns, lime juice",
            null, opens: 720, closes: 1320),
        Food(18, "Court Square Bakery", "A sample bakery submitted by an editor and waiting for administrator approval.",
            "Court Square, Galle Fort", 6.0283, 80.2173, 300, 1200, "Bakery", "Fish buns, butter cake, milk tea",
            "vegetarian", opens: 420, closes: 1140, status: ListingStatus.Pending)
    ];

    private static Listing Attraction(int id, string title, string description, string address, double lat, double lon,
        int fee, int opens, int closes, bool featured = false) =>
        new()
        {
            Id = id, Title = title, Category = ListingCategory.Attraction, Status = ListingStatus.Published,
            Description = description, Address = address, Latitude = lat, Longitude = lon,
            EntryFee = fee, MinPrice = fee, MaxPrice = fee, OpensAtMinute = opens, ClosesAtMinute = closes, IsFeatured = featured
        };

    private static Listing Hotel(int id, string title, string description, string address, double lat, double lon,
        int minPrice, int maxPrice, int stars, string facilities, bool featured = false) =>
        new()
        {
            Id = id, Title = title, Category = ListingCategory.Hotel, Status = ListingStatus.Published,
            Description = description, Address = address, Latitude = lat, Longitude = lon,
            MinPrice = minPrice, MaxPrice = maxPrice, HotelStars = stars, Facilities = facilities, IsFeatured = featured
        };

    private static Listing Food(int id, string title, string description, string address, double lat, double lon,
        int minPrice, int maxPrice, string cuisine, string menu, string? diet, int opens, int closes,
        bool featured = false, ListingStatus status = ListingStatus.Published) =>
        new()
        {
            Id = id, Title = title, Category = ListingCategory.Food, Status = status,
            Description = description, Address = address, Latitude = lat, Longitude = lon,
            MinPrice = minPrice, MaxPrice = maxPrice, Cuisine = cuisine, MenuHighlights = menu, DietTags = diet,
            OpensAtMinute = opens, ClosesAtMinute = closes, IsFeatured = featured
        };

    private static async Task AddAccountAsync(AppDbContext db, string email, string displayName, string passwordVariable, UserRole role)
    {
        var password = Environment.GetEnvironmentVariable(passwordVariable);
        var normalizedEmail = Emails.Normalize(email);
        if (string.IsNullOrEmpty(password) || await db.Users.AnyAsync(user => user.NormalizedEmail == normalizedEmail))
            return;

        if (Passwords.PolicyError(password) is { } error)
            throw new InvalidOperationException($"{passwordVariable}: {error}");

        var user = new User { NormalizedEmail = normalizedEmail, DisplayName = displayName, Role = role };
        user.PasswordHash = Passwords.Hash(user, password);
        db.Users.Add(user);
    }

    /// <summary>
    /// Three sample reviewers whose passwords are random and discarded, so nobody can sign in as them.
    /// Their reviews cover all three moderation states.
    /// </summary>
    private static async Task AddSampleReviewsAsync(AppDbContext db)
    {
        string[] reviewers = ["Amaya (sample)", "Jonas (sample)", "Priya (sample)"];
        var ids = new int[reviewers.Length];
        for (var index = 0; index < reviewers.Length; index++)
        {
            var email = Emails.Normalize($"reviewer{index + 1}@example.test");
            var user = await db.Users.SingleOrDefaultAsync(row => row.NormalizedEmail == email);
            if (user is null)
            {
                user = new User { NormalizedEmail = email, DisplayName = reviewers[index], Role = UserRole.Visitor };
                user.PasswordHash = Passwords.Hash(user, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
                db.Users.Add(user);
                await db.SaveChangesAsync();
            }
            ids[index] = user.Id;
        }

        (int Reviewer, int ListingId, int Rating, string Comment, ReviewStatus Status, int DaysAgo)[] samples =
        [
            (0, 1, 5, "Best at sunset. The walk along the walls from the clock tower takes about fifteen minutes.", ReviewStatus.Published, 40),
            (1, 1, 4, "Lovely views, but bring water and a hat at midday.", ReviewStatus.Published, 12),
            (0, 3, 5, "Generous rice and curry with plenty of vegan dishes.", ReviewStatus.Published, 30),
            (2, 3, 4, "Good food and friendly staff. It gets busy after one o'clock.", ReviewStatus.Published, 8),
            (1, 2, 4, "Quiet courtyard and a good breakfast. Rooms are on the small side.", ReviewStatus.Published, 25),
            (2, 5, 5, "Peaceful and well kept. Read the old gravestones in the floor.", ReviewStatus.Published, 18),
            (0, 8, 4, "Calm water in the morning. Sunbeds cost extra.", ReviewStatus.Published, 15),
            (1, 9, 5, "Worth the short walk through the trees. Great snorkelling.", ReviewStatus.Published, 6),
            (2, 16, 4, "Perfect late-night kottu after the ramparts.", ReviewStatus.Published, 3),
            (0, 14, 4, "The biryani was excellent. Waiting for moderation in the demo.", ReviewStatus.Pending, 1),
            (1, 15, 3, "Nice view, slow service. Waiting for moderation in the demo.", ReviewStatus.Pending, 1),
            (2, 4, 2, "Sample review hidden by a moderator.", ReviewStatus.Hidden, 20)
        ];

        var now = DateTime.UtcNow;
        foreach (var sample in samples)
        {
            var userId = ids[sample.Reviewer];
            if (await db.Reviews.AnyAsync(review => review.UserId == userId && review.ListingId == sample.ListingId) ||
                !await db.Listings.AnyAsync(listing => listing.Id == sample.ListingId))
                continue;
            db.Reviews.Add(new Review
            {
                UserId = userId, ListingId = sample.ListingId, Rating = sample.Rating, Comment = sample.Comment,
                Status = sample.Status, CreatedAtUtc = now.AddDays(-sample.DaysAgo)
            });
        }
    }

    /// <summary>Sample sender data only; the brief forbids collecting real personal data.</summary>
    private static async Task AddSampleEnquiriesAsync(AppDbContext db)
    {
        if (await db.Enquiries.AnyAsync())
            return;
        var now = DateTime.UtcNow;
        db.Enquiries.AddRange(
            new Enquiry { Name = "Sample Cruise Passenger", Email = "cruise.passenger@example.test", CreatedAtUtc = now.AddHours(-30),
                Message = "Our ship docks at 8am for six hours. Which attractions can we walk to from the harbour?" },
            new Enquiry { Name = "Sample Yacht Visitor", Email = "yacht.visitor@example.test", CreatedAtUtc = now.AddHours(-4),
                Message = "Are there vegetarian restaurants inside the Fort that are open late in the evening?" });
    }

    private static async Task AddLighthousePhotoAsync(AppDbContext db, DataStore store)
    {
        const string storageName = "b78e2395fd504229877d81fd2b546275.jpg";
        var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "lighthouse.jpg");
        if (!File.Exists(fixture) || !await db.Listings.AnyAsync(listing => listing.Id == 1 && listing.DeletedAtUtc == null)
            || await db.Photos.AnyAsync(photo => photo.StorageName == storageName))
            return;

        File.Copy(fixture, Path.Combine(store.MediaDirectory, storageName), overwrite: true);
        db.Photos.Add(new Photo { ListingId = 1, StorageName = storageName,
            AltText = "Galle Lighthouse behind the Fort's seaside ramparts",
            Credit = "Galle Lighthouse 1 by Philip Nalangan, resized",
            LicenseUrl = "https://creativecommons.org/licenses/by/4.0/",
            SourceUrl = "https://commons.wikimedia.org/wiki/File:Galle_Lighthouse_1.jpg" });
    }
}
