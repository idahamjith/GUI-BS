using GalleFort.Api;
using GalleFort.Shared;

namespace GalleFort.Tests;

/// <summary>
/// One seeded SQLite database in a temporary folder, shared by every test in the run.
/// Tests create their own uniquely named rows, so they can run in parallel without clashing.
/// </summary>
public static class TestDatabase
{
    public const string AdminEmail = "admin@example.test";
    public const string EditorEmail = "editor@example.test";
    public const string VisitorEmail = "visitor@example.test";
    public const string AdminPassword = "test-admin-passphrase-1";
    public const string EditorPassword = "test-editor-passphrase-1";
    public const string VisitorPassword = "test-visitor-passphrase-1";

    private static readonly Lazy<DataStore> Instance = new(Create, LazyThreadSafetyMode.ExecutionAndPublication);

    public static DataStore Store => Instance.Value;

    private static DataStore Create()
    {
        var root = Path.Combine(Path.GetTempPath(), "gallefort-tests", Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("GALLEFORT_DB_PATH", Path.Combine(root, "gallefort.db"));
        Environment.SetEnvironmentVariable("GALLEFORT_MEDIA_PATH", Path.Combine(root, "photos"));
        Environment.SetEnvironmentVariable("GALLEFORT_DEMO_ADMIN_PASSWORD", AdminPassword);
        Environment.SetEnvironmentVariable("GALLEFORT_DEMO_EDITOR_PASSWORD", EditorPassword);
        Environment.SetEnvironmentVariable("GALLEFORT_DEMO_VISITOR_PASSWORD", VisitorPassword);

        var store = DataStore.FromEnvironment();
        DemoSetup.RunAsync(store).GetAwaiter().GetResult();
        return store;
    }

    public static async Task<StaffSession> SignInAsync(string email, string password) =>
        await new StaffCatalogue(Store, TimeProvider.System).SignInAsync(email, password)
        ?? throw new InvalidOperationException("Test staff sign-in failed.");

    public static string Unique(string prefix) => $"{prefix} {Guid.NewGuid():N}"[..(prefix.Length + 9)];
}
