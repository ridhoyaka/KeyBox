using System.Text;
using System.Text.Json;

namespace KeyBoxDesktop.Utilities;

/// <summary>
/// Thin wrapper around System.Text.Json for consistent serialization options.
/// </summary>
public static class JsonHelper
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true
    };

    public static string Serialize<T>(T obj) =>
        JsonSerializer.Serialize(obj, Options);

    public static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options)
        ?? throw new JsonException($"Deserialisasi {typeof(T).Name} menghasilkan null.");

    public static byte[] SerializeToUtf8Bytes<T>(T obj) =>
        Encoding.UTF8.GetBytes(Serialize(obj));

    public static T DeserializeFromUtf8Bytes<T>(byte[] bytes) =>
        Deserialize<T>(Encoding.UTF8.GetString(bytes));
}
