using System.ComponentModel;
using System.Diagnostics;

namespace ContentPackageBuilder;

internal sealed class AudioOptimizer
{
    private const string ExecutableName = "ffmpeg";
    private const string PathEnvironmentVariable = "PATH";
    private const string OverrideEnvironmentVariable = "FFMPEG_PATH";
    private const string Quality = "4";
    private const int SampleRate = 44100;

    private readonly string executablePath;

    private AudioOptimizer(string executablePath) => this.executablePath = executablePath;

    internal static bool TryLocate(out AudioOptimizer? optimizer, out string error)
    {
        var configured = Environment.GetEnvironmentVariable(OverrideEnvironmentVariable);

        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (File.Exists(configured))
            {
                optimizer = new AudioOptimizer(Path.GetFullPath(configured));
                error = string.Empty;
                return true;
            }

            optimizer = null;
            error = $"'{OverrideEnvironmentVariable}' points at '{configured}', which does not exist.";
            return false;
        }

        var fileName = OperatingSystem.IsWindows() ? ExecutableName + ".exe" : ExecutableName;

        foreach (var directory in (Environment.GetEnvironmentVariable(PathEnvironmentVariable) ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var candidate = Path.Combine(directory, fileName);

            if (!File.Exists(candidate))
            {
                continue;
            }

            optimizer = new AudioOptimizer(candidate);
            error = string.Empty;
            return true;
        }

        optimizer = null;
        error = $"{ExecutableName} was not found. Install it and put it on PATH, or set {OverrideEnvironmentVariable} to the executable path.";
        return false;
    }

    internal bool TryTranscode(string sourcePath, string destinationPath, out string error)
    {
        var startInfo = new ProcessStartInfo(executablePath)
        {
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in BuildArguments(sourcePath, destinationPath))
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(startInfo);

            if (process is null)
            {
                error = "Failed to start ffmpeg.";
                return false;
            }

            var standardError = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (process.ExitCode is not 0)
            {
                error = $"ffmpeg exited with code {process.ExitCode}: {standardError.Trim()}";
                return false;
            }

            error = string.Empty;
            return true;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            error = $"Failed to run ffmpeg: {exception.Message}";
            return false;
        }
    }

    private static IEnumerable<string> BuildArguments(string sourcePath, string destinationPath) =>
    [
        "-hide_banner",
        "-loglevel", "error",
        "-y",
        "-fflags", "+bitexact",
        "-flags:a", "+bitexact",
        "-i", sourcePath,
        "-map_metadata", "-1",
        "-ac", "1",
        "-ar", SampleRate.ToString(),
        "-c:a", "libvorbis",
        "-q:a", Quality,
        destinationPath,
    ];
}
