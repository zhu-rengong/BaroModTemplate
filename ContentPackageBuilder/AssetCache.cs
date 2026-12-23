using System.Security.Cryptography;
using System.Text.Json;

namespace ContentPackageBuilder;

internal sealed record AssetCacheEntry(
    string SourceSha256,
    AssetOptimization Optimization,
    string Codec,
    string OutputSha256,
    long OutputLength,
    long OriginalLength,
    string? PayloadFileName);

internal sealed class AssetCache
{
    private const string IndexFileName = "index.json";

    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly Dictionary<string, AssetCacheEntry> entries;

    private AssetCache(string directory, Dictionary<string, AssetCacheEntry> entries)
    {
        Directory = directory;
        this.entries = entries;
    }

    internal string Directory { get; }

    internal static AssetCache Load(string directory)
    {
        var index = Path.Combine(directory, IndexFileName);
        Dictionary<string, AssetCacheEntry>? stored = null;

        if (File.Exists(index))
        {
            try
            {
                stored = JsonSerializer.Deserialize<Dictionary<string, AssetCacheEntry>>(File.ReadAllText(index), SerializerOptions);
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                stored = null;
            }
        }

        return new AssetCache(directory, stored is null
            ? new Dictionary<string, AssetCacheEntry>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, AssetCacheEntry>(stored, StringComparer.OrdinalIgnoreCase));
    }

    internal bool TryGet(string relativePath, string sourceSha256, AssetOptimization optimization, string codec, out AssetCacheEntry entry) =>
        entries.TryGetValue(relativePath, out entry!)
        && entry.Optimization == optimization
        && string.Equals(entry.Codec, codec, StringComparison.Ordinal)
        && string.Equals(entry.SourceSha256, sourceSha256, StringComparison.Ordinal);

    internal void Set(string relativePath, AssetCacheEntry entry) => entries[relativePath] = entry;

    internal string GetPayloadPath(string fileName) => Path.Combine(Directory, fileName);

    internal void Save()
    {
        System.IO.Directory.CreateDirectory(Directory);

        using var stream = File.Create(Path.Combine(Directory, IndexFileName));
        JsonSerializer.Serialize(stream, entries, SerializerOptions);
    }

    internal static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
