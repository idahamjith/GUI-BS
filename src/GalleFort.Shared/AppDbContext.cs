using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GalleFort.Shared;

/// <summary>
/// The single EF Core context shared by the API and the WPF admin app. Check constraints repeat the
/// most important validation rules so that a bug in one app cannot store an impossible listing.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<Photo> Photos => Set<Photo>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Favourite> Favourites => Set<Favourite>();
    public DbSet<VisitorSession> VisitorSessions => Set<VisitorSession>();
    public DbSet<Enquiry> Enquiries => Set<Enquiry>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    /// <summary>
    /// SQLite stores DateTime as text without a time zone, so values would be read back as "unspecified".
    /// Every DateTime in this model is UTC: mark it so on read, and JSON responses then end in "Z".
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configuration.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder model)
    {
        var listings = model.Entity<Listing>();
        listings.Property(listing => listing.Version).IsConcurrencyToken();
        listings.HasIndex(listing => new { listing.Status, listing.Category, listing.SearchTitle });
        listings.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Listings_Price", "MinPrice >= 0 AND MaxPrice >= MinPrice");
            table.HasCheckConstraint("CK_Listings_State", "Category BETWEEN 0 AND 2 AND Status BETWEEN 0 AND 3");
            table.HasCheckConstraint("CK_Listings_Featured", "IsFeatured = 0 OR (Status = 2 AND DeletedAtUtc IS NULL)");
            table.HasCheckConstraint("CK_Listings_Position",
                "(Latitude IS NULL AND Longitude IS NULL AND Status <> 2) OR " +
                "(Latitude IS NOT NULL AND Longitude IS NOT NULL AND Latitude BETWEEN -90 AND 90 AND Longitude BETWEEN -180 AND 180)");
        });

        model.Entity<Photo>().HasIndex(photo => new { photo.ListingId, photo.DisplayOrder });
        model.Entity<Photo>().HasIndex(photo => photo.StorageName).IsUnique();

        var reviews = model.Entity<Review>();
        reviews.HasOne(review => review.User).WithMany().HasForeignKey(review => review.UserId);
        reviews.HasIndex(review => new { review.UserId, review.ListingId }).IsUnique();
        reviews.HasIndex(review => new { review.ListingId, review.Status });
        reviews.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Reviews_Rating", "Rating BETWEEN 1 AND 5");
            table.HasCheckConstraint("CK_Reviews_Status", "Status BETWEEN 0 AND 2");
        });

        var users = model.Entity<User>();
        users.HasIndex(user => user.NormalizedEmail).IsUnique();
        users.ToTable(table => table.HasCheckConstraint("CK_Users_Role", "Role BETWEEN 0 AND 2"));

        var favourites = model.Entity<Favourite>();
        favourites.HasKey(favourite => new { favourite.UserId, favourite.ListingId });
        favourites.HasOne<User>().WithMany().HasForeignKey(favourite => favourite.UserId);
        favourites.HasOne<Listing>().WithMany().HasForeignKey(favourite => favourite.ListingId);

        var sessions = model.Entity<VisitorSession>();
        sessions.HasIndex(session => session.TokenHash).IsUnique();
        sessions.HasIndex(session => session.ExpiresAtUtc);
        sessions.HasOne<User>().WithMany().HasForeignKey(session => session.UserId);

        var audit = model.Entity<AuditEvent>();
        audit.HasOne<Listing>().WithMany().HasForeignKey(entry => entry.ListingId);
        audit.HasOne<User>().WithMany().HasForeignKey(entry => entry.ActorId);
    }
}
