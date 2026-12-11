namespace GalleFort.Shared;

// Request and response records for the visitor API routes. Like CatalogueContracts.cs, this file has no
// dependencies, so the Android app compiles the same file instead of keeping its own copy of the contract.

public sealed record VisitorRegistration(string? Email, string? Password, string? DisplayName);

public sealed record VisitorCredentials(string? Email, string? Password);

/// <summary>Returned by register and login. The token is shown to the client once and never stored.</summary>
public sealed record VisitorToken(string AccessToken, DateTime ExpiresAtUtc);

public sealed record ReviewInput(int? Rating, string? Comment);
