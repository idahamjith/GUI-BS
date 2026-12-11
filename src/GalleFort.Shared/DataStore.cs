using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GalleFort.Shared;

public sealed record DataStore(string DatabasePath, string MediaDirectory) : IDbContextFactory<AppDbContext>
{
    public static DataStore FromEnvironment()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var root = Path.Combine(local, "GalleFortTourism");
        return new DataStore(
            ResolvePath("GALLEFORT_DB_PATH", Path.Combine(root, "gallefort.db")),
            ResolvePath("GALLEFORT_MEDIA_PATH", Path.Combine(root, "photos")));
    }

    public DbContextOptions<AppDbContext> Options(bool allowCreate = false)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = allowCreate ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            DefaultTimeout = 5
        };
        return new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection.ConnectionString).Options;
    }

    public AppDbContext CreateDbContext() => new(Options());

    public Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(CreateDbContext());

    public async Task VerifyAsync()
    {
        if (!File.Exists(DatabasePath) || !Directory.Exists(MediaDirectory))
            throw new InvalidOperationException("Run the API with --setup first. Check that both apps use the same data paths.");

        await using var db = CreateDbContext();
        var expected = db.Database.GetMigrations();
        var applied = await db.Database.GetAppliedMigrationsAsync();
        if (!expected.Any() || !expected.SequenceEqual(applied))
            throw new InvalidOperationException("The database schema differs from this build. Run setup with the matching build.");
    }

    private static string ResolvePath(string key, string fallback)
    {
        var path = Environment.GetEnvironmentVariable(key) ?? fallback;
        if (!Path.IsPathFullyQualified(path))
            throw new InvalidOperationException($"{key} must be an absolute path.");

        return Path.GetFullPath(path);
    }
}
