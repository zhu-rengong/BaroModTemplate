namespace ContentPackageBuilder;

internal sealed record OptimizedAsset(string RelativePath, string PayloadPath, long Length, string Sha256, bool Transformed);

internal sealed class AssetOptimizer
{
    private const string TextureCodec = "png-palette-adaptive-v1";
    private const string AudioCodec = "ogg-vorbis-q4-v1";

    private readonly AssetCache cache;
    private readonly AssetOptimization optimization;
    private readonly TextureOptimizer textures = new();
    private readonly AudioOptimizer? audio;
    private readonly Dictionary<string, string> sourceHashes = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> counted = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> failures = [];

    private AssetOptimizer(AssetCache cache, AssetOptimization optimization, AudioOptimizer? audio)
    {
        this.cache = cache;
        this.optimization = optimization;
        this.audio = audio;
    }

    internal IReadOnlyList<string> Failures => failures;

    internal AssetOptimization Mode => optimization;

    internal int HandledCount { get; private set; }

    internal int EncodedCount { get; private set; }

    internal int ReusedCount { get; private set; }

    internal int KeptCount { get; private set; }

    internal long OriginalBytes { get; private set; }

    internal long OptimizedBytes { get; private set; }

    internal static bool TryCreate(AssetCache cache, AssetOptimization optimization, out AssetOptimizer? optimizer, out string error)
    {
        AudioOptimizer? audio = null;

        if ((optimization & AssetOptimization.Audio) != 0 && !AudioOptimizer.TryLocate(out audio, out error))
        {
            optimizer = null;
            return false;
        }

        optimizer = new AssetOptimizer(cache, optimization, audio);
        error = string.Empty;
        return true;
    }

    internal bool Handles(string relativePath) => AssetOptimizationOptions.IsEligible(relativePath, optimization);

    internal bool TryGetExpected(string relativePath, FileInfo source, out OptimizedAsset asset)
    {
        asset = null!;

        if (!Handles(relativePath))
        {
            return false;
        }

        var codec = GetCodec(relativePath);
        var sourceHash = GetSourceHash(relativePath, source);

        if (!cache.TryGet(relativePath, sourceHash, optimization, codec, out var entry))
        {
            return false;
        }

        asset = ToAsset(relativePath, source, entry);
        Count(relativePath, asset, entry.OriginalLength, reused: true, kept: !asset.Transformed);
        return true;
    }

    internal OptimizedAsset Resolve(string relativePath, FileInfo source)
    {
        if (TryGetExpected(relativePath, source, out var cached))
        {
            return cached;
        }

        var sourceHash = GetSourceHash(relativePath, source);
        var codec = GetCodec(relativePath);

        return AssetOptimizationOptions.IsTexture(relativePath, optimization)
            ? ResolveTexture(relativePath, source, sourceHash, codec)
            : ResolveAudio(relativePath, source, sourceHash, codec);
    }

    internal void Save() => cache.Save();

    private OptimizedAsset ResolveTexture(string relativePath, FileInfo source, string sourceHash, string codec)
    {
        var bytes = textures.TryOptimize(source.FullName, out _);

        if (bytes is null || bytes.Length >= source.Length)
        {
            return Keep(relativePath, source, sourceHash, codec);
        }

        var payloadPath = cache.GetPayloadPath(GetPayloadFileName(relativePath));
        Directory.CreateDirectory(cache.Directory);
        File.WriteAllBytes(payloadPath, bytes);
        return Store(relativePath, source, sourceHash, codec, payloadPath);
    }

    private OptimizedAsset ResolveAudio(string relativePath, FileInfo source, string sourceHash, string codec)
    {
        var payloadPath = cache.GetPayloadPath(GetPayloadFileName(relativePath));
        Directory.CreateDirectory(cache.Directory);

        var error = "ffmpeg is not available.";
        var transcoded = audio is not null && audio.TryTranscode(source.FullName, payloadPath, out error);

        if (!transcoded)
        {
            failures.Add($"{relativePath}: {error}");
            return Keep(relativePath, source, sourceHash, codec, store: false);
        }

        if (new FileInfo(payloadPath).Length >= source.Length)
        {
            File.Delete(payloadPath);
            return Keep(relativePath, source, sourceHash, codec);
        }

        return Store(relativePath, source, sourceHash, codec, payloadPath);
    }

    private OptimizedAsset Store(string relativePath, FileInfo source, string sourceHash, string codec, string payloadPath)
    {
        var payload = new FileInfo(payloadPath);
        var entry = new AssetCacheEntry(
            sourceHash,
            optimization,
            codec,
            AssetCache.HashFile(payloadPath),
            payload.Length,
            source.Length,
            payload.Name);

        cache.Set(relativePath, entry);

        var asset = new OptimizedAsset(relativePath, payloadPath, payload.Length, entry.OutputSha256, true);
        Count(relativePath, asset, source.Length, reused: false, kept: false);
        return asset;
    }

    private OptimizedAsset Keep(string relativePath, FileInfo source, string sourceHash, string codec, bool store = true)
    {
        if (store)
        {
            var entry = new AssetCacheEntry(sourceHash, optimization, codec, sourceHash, source.Length, source.Length, null);
            cache.Set(relativePath, entry);
        }

        var asset = new OptimizedAsset(relativePath, source.FullName, source.Length, sourceHash, false);
        Count(relativePath, asset, source.Length, reused: false, kept: true);
        return asset;
    }

    private void Count(string relativePath, OptimizedAsset asset, long originalLength, bool reused, bool kept)
    {
        if (!counted.Add(relativePath))
        {
            return;
        }

        HandledCount++;
        OriginalBytes += originalLength;
        OptimizedBytes += asset.Length;

        if (reused)
        {
            ReusedCount++;
        }

        if (kept)
        {
            KeptCount++;
        }

        if (!reused && !kept)
        {
            EncodedCount++;
        }
    }

    private string GetCodec(string relativePath) =>
        AssetOptimizationOptions.IsTexture(relativePath, optimization) ? TextureCodec : AudioCodec;

    private string GetSourceHash(string relativePath, FileInfo source)
    {
        if (sourceHashes.TryGetValue(relativePath, out var hash))
        {
            return hash;
        }

        hash = AssetCache.HashFile(source.FullName);
        sourceHashes[relativePath] = hash;
        return hash;
    }

    private static string GetPayloadFileName(string relativePath) => relativePath.Replace('/', '.');

    private OptimizedAsset ToAsset(string relativePath, FileInfo source, AssetCacheEntry entry) =>
        new(
            relativePath,
            entry.PayloadFileName is null ? source.FullName : cache.GetPayloadPath(entry.PayloadFileName),
            entry.OutputLength,
            entry.OutputSha256,
            entry.PayloadFileName is not null);
}
