using System.Collections.Frozen;

namespace ContentPackageBuilder;

[Flags]
internal enum AssetOptimization : byte
{
    None = 0,
    Textures = 1 << 0,
    Audio = 1 << 1,
    All = Textures | Audio,
}

internal static class AssetOptimizationOptions
{
    private const string ContentPrefix = "Content/";
    private const string TextureExtension = ".png";
    private const string AudioExtension = ".ogg";
    private const string TexturesName = "Textures";
    private const string AudioName = "Audio";

    private static readonly FrozenSet<string> ExcludedTextures = new[]
    {
        "Content/Items/DescendantDevicesUI.png",
        "Content/Items/DeviceUIAtlas.png",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] ExcludedTextureDirectories = ["Content/UI/"];

    internal static bool TryParse(string value, out AssetOptimization optimization, out string error)
    {
        optimization = AssetOptimization.None;

        foreach (var token in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parsed = token.ToLowerInvariant() switch
            {
                "textures" or "texture" => AssetOptimization.Textures,
                "audio" or "sounds" => AssetOptimization.Audio,
                "all" => AssetOptimization.All,
                "none" => AssetOptimization.None,
                _ => (AssetOptimization)byte.MaxValue,
            };

            if (parsed is (AssetOptimization)byte.MaxValue)
            {
                error = $"Unknown asset type '{token}'. Expected Textures, Audio, All or None.";
                return false;
            }

            optimization |= parsed;
        }

        error = string.Empty;
        return true;
    }

    internal static string Format(AssetOptimization optimization)
    {
        var names = new List<string>(2);

        if ((optimization & AssetOptimization.Textures) != 0)
        {
            names.Add(TexturesName);
        }

        if ((optimization & AssetOptimization.Audio) != 0)
        {
            names.Add(AudioName);
        }

        return names.Count == 0 ? "None" : string.Join(", ", names);
    }

    internal static bool IsTexture(string relativePath, AssetOptimization optimization) =>
        (optimization & AssetOptimization.Textures) != 0
        && relativePath.StartsWith(ContentPrefix, StringComparison.OrdinalIgnoreCase)
        && relativePath.EndsWith(TextureExtension, StringComparison.OrdinalIgnoreCase)
        && !ExcludedTextures.Contains(relativePath)
        && !ExcludedTextureDirectories.Any(directory => relativePath.StartsWith(directory, StringComparison.OrdinalIgnoreCase));

    internal static bool IsAudio(string relativePath, AssetOptimization optimization) =>
        (optimization & AssetOptimization.Audio) != 0
        && relativePath.StartsWith(ContentPrefix, StringComparison.OrdinalIgnoreCase)
        && relativePath.EndsWith(AudioExtension, StringComparison.OrdinalIgnoreCase);

    internal static bool IsEligible(string relativePath, AssetOptimization optimization) =>
        IsTexture(relativePath, optimization) || IsAudio(relativePath, optimization);
}
