using System.Text.Json.Serialization;

namespace KeyBoxDesktop.Models;

/// <summary>
/// A single secret entry stored inside the encrypted vault payload.
/// </summary>
public class KeyEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("secretType")]
    public string SecretType { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("secret")]
    public string Secret { get; set; } = string.Empty;

    [JsonPropertyName("urlOrApp")]
    public string UrlOrApp { get; set; } = string.Empty;

    [JsonPropertyName("notes")]
    public string Notes { get; set; } = string.Empty;

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = new();

    [JsonPropertyName("createdAt")]
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");

    [JsonPropertyName("updatedAt")]
    public string UpdatedAt { get; set; } = DateTime.UtcNow.ToString("o");

    /// <summary>Returns a shallow clone with the same data.</summary>
    public KeyEntry Clone() => new()
    {
        Id = Id,
        Title = Title,
        Category = Category,
        SecretType = SecretType,
        Username = Username,
        Secret = Secret,
        UrlOrApp = UrlOrApp,
        Notes = Notes,
        Tags = new List<string>(Tags),
        CreatedAt = CreatedAt,
        UpdatedAt = UpdatedAt
    };
}

/// <summary>
/// Predefined secret type options.
/// </summary>
public static class SecretTypes
{
    public static readonly IReadOnlyList<string> All = new[]
    {
        "Product Key",
        "API Key",
        "Token",
        "Serial Number",
        "Database Credential",
        "Server/Hosting",
        "Project Secret",
        "Other"
    };
}

/// <summary>
/// Predefined category options.
/// </summary>
public static class Categories
{
    public static readonly IReadOnlyList<string> All = new[]
    {
        "Software License",
        "Product Key",
        "Serial Number",
        "API Key",
        "Token",
        "Database Credential",
        "Server/Hosting",
        "Project Secret",
        "Other"
    };
}
