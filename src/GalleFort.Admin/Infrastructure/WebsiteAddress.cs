namespace GalleFort.Admin.Infrastructure;

/// <summary>
/// Where the API serves the public website, so staff can open a published listing's page and its printable
/// QR sign. Set GALLEFORT_WEBSITE_URL to the computer's network address (for example http://192.168.1.20:5000)
/// so the QR codes work on phones; without it the app uses http://localhost:5000, the API's default address.
/// </summary>
public static class WebsiteAddress
{
    public const string Variable = "GALLEFORT_WEBSITE_URL";
    public static readonly Uri Default = new("http://localhost:5000/");

    public static Uri FromEnvironment() => Parse(Environment.GetEnvironmentVariable(Variable));

    /// <summary>Keeps only the scheme, host and port: the website's pages all start at the root.</summary>
    public static Uri Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Default;
        if (Uri.TryCreate(value.Trim(), UriKind.Absolute, out var address)
            && address.Scheme is "http" or "https" && address.Host.Length > 0 && address.UserInfo.Length == 0)
            return new Uri(address.GetLeftPart(UriPartial.Authority) + "/");
        throw new InvalidOperationException($"{Variable} must be a website address such as http://192.168.1.20:5000.");
    }
}
