using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;

return await AcaiUpdater.RunAsync(args);

internal static class AcaiUpdater
{
    private const int ExitUpToDate = 10;
    private const string MatrixUrl = "https://raw.githubusercontent.com/acai-lang/acai-language/refs/heads/main/upgrade-matrix.txt";
    private const string MatrixFallbackUrl = "https://raw.githubusercontent.com/acai-lang/acai-language/main/upgrade-matrix.txt";
    private const string Owner = "acai-lang";
    private const string Repository = "acai-language";

    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            var options = ParseArguments(args);
            if (!int.TryParse(options["wait-pid"], out var parentPid) || parentPid <= 0)
                throw new ArgumentException("Missing or invalid --wait-pid.");

            var installDirectory = Path.GetFullPath(options["install-dir"] ?? throw new ArgumentException("Missing --install-dir."));
            var statusFile = options.TryGetValue("status-file", out var statusPath)
                ? statusPath
                : null;

            var versionFile = Path.Combine(installDirectory, "metadata", "VERSION");
            if (!File.Exists(versionFile))
                throw new FileNotFoundException("Could not find metadata/VERSION in the Acai install directory.", versionFile);

            var currentVersion = (await File.ReadAllTextAsync(versionFile)).Trim();
            if (string.IsNullOrWhiteSpace(currentVersion))
                throw new InvalidDataException("metadata/VERSION is empty.");

            var channel = options.TryGetValue("channel", out var requestedChannel)
                ? requestedChannel.ToLowerInvariant()
                : currentVersion.Contains("-beta.", StringComparison.OrdinalIgnoreCase) ? "beta" : "stable";
            if (channel is not ("beta" or "stable"))
                throw new ArgumentException("Channel must be 'stable' or 'beta'.");

            Console.WriteLine($"Acai updater: {currentVersion} ({channel})");
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AcaiUpdater", "1.0"));

            var matrix = await DownloadMatrixAsync(client);
            var latestKey = channel == "beta" ? "latest-beta" : "latest";
            if (!matrix.TryGetValue(latestKey, out var targetVersion) || string.IsNullOrWhiteSpace(targetVersion))
                throw new InvalidDataException($"The update matrix does not define '{latestKey}'.");

            targetVersion = targetVersion.Trim();
            if (!IsTargetNewer(currentVersion, targetVersion))
            {
                WriteStatus(statusFile, "up-to-date:" + currentVersion);
                Console.WriteLine($"Acai {currentVersion} is already on the newest {channel} version ({targetVersion}).");
                return ExitUpToDate;
            }

            WriteStatus(statusFile, "update-ready:" + targetVersion);
            await WaitForParentExitAsync(parentPid);

            var assetName = GetAssetName();
            var assetUrl = $"https://github.com/acai-lang/acai-language/releases/download/{Uri.EscapeDataString(targetVersion)}/{assetName}";
            var workDirectory = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath!)!, "payload");
            Directory.CreateDirectory(workDirectory);
            var downloadPath = Path.Combine(workDirectory, assetName);
            await DownloadToFileAsync(client, assetUrl, downloadPath);

            if (OperatingSystem.IsWindows())
            {
                await RunWindowsInstallerAsync(downloadPath);
            }
            else if (OperatingSystem.IsLinux())
            {
                await InstallLinuxArchiveAsync(downloadPath, targetVersion, installDirectory);
            }
            else if (OperatingSystem.IsMacOS())
            {
                await RunMacInstallerAsync(downloadPath);
            }
            else
            {
                throw new PlatformNotSupportedException("Acai updates are not supported on this OS.");
            }

            Console.WriteLine($"Acai update to {targetVersion} finished.");
            WriteStatus(GetStatusFileArgument(args), "updated:" + targetVersion);
            return 0;
        }
        catch (Exception exception)
        {
            WriteStatus(GetStatusFileArgument(args), "error:" + exception.Message);
            Console.Error.WriteLine($"Acai updater error: {exception.Message}");
            return 1;
        }
    }

    private static Dictionary<string, string> ParseArguments(string[] args)
    {
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < args.Length; index++)
        {
            if (args[index] is not ("--wait-pid" or "--install-dir" or "--channel" or "--status-file"))
                throw new ArgumentException($"Unknown argument '{args[index]}'.");
            if (++index >= args.Length)
                throw new ArgumentException($"Missing value for '{args[index - 1]}'.");
            options[args[index - 1][2..]] = args[index];
        }
        if (!options.ContainsKey("wait-pid") || !options.ContainsKey("install-dir"))
            throw new ArgumentException("Usage: acai.updater --wait-pid <pid> --install-dir <path> --status-file <path> [--channel stable|beta]");
        return options;
    }

    private static async Task WaitForParentExitAsync(int processId)
    {
        try
        {
            using var parent = Process.GetProcessById(processId);
            Console.WriteLine($"Waiting for Acai process {processId} to exit...");
            await parent.WaitForExitAsync();
        }
        catch (ArgumentException)
        {
            // The parent has already exited.
        }
    }

    private static async Task<Dictionary<string, string>> DownloadMatrixAsync(HttpClient client)
    {
        using var response = await client.GetAsync(MatrixUrl, HttpCompletionOption.ResponseHeadersRead);
        if (!response.IsSuccessStatusCode)
        {
            using var fallbackResponse = await client.GetAsync(MatrixFallbackUrl, HttpCompletionOption.ResponseHeadersRead);
            fallbackResponse.EnsureSuccessStatusCode();
            return await ParseMatrixResponseAsync(fallbackResponse);
        }
        response.EnsureSuccessStatusCode();
        return await ParseMatrixResponseAsync(response);
    }

    private static async Task<Dictionary<string, string>> ParseMatrixResponseAsync(HttpResponseMessage response)
    {
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);
        var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadLineAsync() is { } line)
        {
            line = line.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var equalsIndex = line.IndexOf('=');
            if (equalsIndex <= 0) continue;
            entries[line[..equalsIndex].Trim()] = line[(equalsIndex + 1)..].Trim();
        }
        return entries;
    }

    private static async Task DownloadToFileAsync(HttpClient client, string url, string path)
    {
        Console.WriteLine($"Downloading {url}");
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync();
        await using var destination = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
        await source.CopyToAsync(destination);
    }

    private static string GetAssetName()
    {
        if (OperatingSystem.IsWindows() && RuntimeInformation.OSArchitecture == Architecture.X64)
            return "acai-windows-x64.exe";
        if (OperatingSystem.IsLinux() && RuntimeInformation.OSArchitecture == Architecture.X64)
            return "acai-linux-x64.tar.gz";
        if (OperatingSystem.IsMacOS() && RuntimeInformation.OSArchitecture == Architecture.Arm64)
            return "Acai-mac-arm64.pkg";
        throw new PlatformNotSupportedException($"No Acai package is defined for {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture}).");
    }

    private static async Task RunWindowsInstallerAsync(string packagePath)
    {
        var installer = new ProcessStartInfo(packagePath) { UseShellExecute = true, Verb = "runas" };
        using var process = Process.Start(installer) ?? throw new InvalidOperationException("Could not start the Acai installer.");
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new InvalidOperationException($"Installer exited with code {process.ExitCode}.");
    }

    private static async Task RunMacInstallerAsync(string packagePath)
    {
        var startInfo = new ProcessStartInfo("installer") { UseShellExecute = false };
        startInfo.ArgumentList.Add("-pkg");
        startInfo.ArgumentList.Add(packagePath);
        startInfo.ArgumentList.Add("-target");
        startInfo.ArgumentList.Add("/");
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start macOS installer.");
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new InvalidOperationException($"macOS installer exited with code {process.ExitCode}.");
    }

    private static async Task InstallLinuxArchiveAsync(string archivePath, string targetVersion, string installDirectory)
    {
        var stagingDirectory = Path.Combine(Path.GetTempPath(), "Acai-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDirectory);
        try
        {
            await using (var file = File.OpenRead(archivePath))
            await using (var gzip = new GZipStream(file, CompressionMode.Decompress))
                TarFile.ExtractToDirectory(gzip, stagingDirectory, overwriteFiles: false);

            var payloadRoot = Directory.GetFiles(stagingDirectory, "VERSION", SearchOption.AllDirectories)
                .Select(versionPath => Directory.GetParent(Path.GetDirectoryName(versionPath)!)?.FullName)
                .FirstOrDefault(root =>
                    root is not null &&
                    File.Exists(Path.Combine(root, "bin", "acai")) &&
                    File.Exists(Path.Combine(root, "bin", "acai.updater")));
            if (payloadRoot is null)
                throw new InvalidDataException("The Linux package did not contain metadata/VERSION and the expected bin/acai executables.");

            await CopyDirectoryAsync(payloadRoot, installDirectory);
            var installedVersion = Path.Combine(installDirectory, "metadata", "VERSION");
            if (!File.Exists(installedVersion) || !string.Equals((await File.ReadAllTextAsync(installedVersion)).Trim(), targetVersion, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The extracted package did not install the expected version metadata.");

            if (!OperatingSystem.IsWindows())
            {
                var executableMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                     UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                                     UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
                File.SetUnixFileMode(Path.Combine(installDirectory, "bin", "acai"), executableMode);
                File.SetUnixFileMode(Path.Combine(installDirectory, "bin", "acai.updater"), executableMode);
                var tccExecutable = Path.Combine(installDirectory, "tools", "tcc", "linux", "tcc");
                if (File.Exists(tccExecutable))
                    File.SetUnixFileMode(tccExecutable, executableMode);
            }
        }
        finally
        {
            try { Directory.Delete(stagingDirectory, recursive: true); } catch { }
            try { File.Delete(archivePath); } catch { }
        }
    }

    private static async Task CopyDirectoryAsync(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destinationFile = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destinationFile)!);
            await using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
            await using var output = new FileStream(destinationFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
            await input.CopyToAsync(output);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(destinationFile, File.GetUnixFileMode(file));
        }
        if (!OperatingSystem.IsWindows())
        {
            foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories).OrderByDescending(path => path.Length))
                File.SetUnixFileMode(
                    Path.Combine(destination, Path.GetRelativePath(source, directory)),
                    File.GetUnixFileMode(directory));
        }
    }

    private static bool IsTargetNewer(string currentVersion, string targetVersion)
    {
        if (TryParseVersion(currentVersion, out var current) && TryParseVersion(targetVersion, out var target))
        {
            for (var index = 0; index < 3; index++)
            {
                if (target.Core[index] != current.Core[index])
                    return target.Core[index] > current.Core[index];
            }

            if (string.Equals(current.Prerelease, target.Prerelease, StringComparison.OrdinalIgnoreCase)) return false;
            if (string.IsNullOrEmpty(current.Prerelease)) return false;
            if (string.IsNullOrEmpty(target.Prerelease)) return true;

            if (TryGetBetaNumber(current.Prerelease, out var currentBeta) && TryGetBetaNumber(target.Prerelease, out var targetBeta))
                return targetBeta > currentBeta;

            return string.Compare(target.Prerelease, current.Prerelease, StringComparison.OrdinalIgnoreCase) > 0;
        }

        return !string.Equals(currentVersion, targetVersion, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParseVersion(string version, out (int[] Core, string Prerelease) parsed)
    {
        parsed = (new[] { 0, 0, 0 }, string.Empty);
        version = version.Trim().TrimStart('v', 'V');
        var prereleaseIndex = version.IndexOf('-');
        var prerelease = prereleaseIndex >= 0 ? version[(prereleaseIndex + 1)..] : string.Empty;
        var coreText = prereleaseIndex >= 0 ? version[..prereleaseIndex] : version;
        var coreParts = coreText.Split('.');
        if (coreParts.Length != 3 || !int.TryParse(coreParts[0], out var major) || !int.TryParse(coreParts[1], out var minor) || !int.TryParse(coreParts[2], out var patch))
            return false;
        parsed = (new[] { major, minor, patch }, prerelease);
        return true;
    }

    private static bool TryGetBetaNumber(string prerelease, out int betaNumber)
    {
        betaNumber = 0;
        var marker = "beta.";
        var index = prerelease.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        return index == 0 && int.TryParse(prerelease[(index + marker.Length)..], out betaNumber);
    }

    private static void WriteStatus(string? statusFile, string status)
    {
        if (string.IsNullOrWhiteSpace(statusFile)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(statusFile)!);
            File.WriteAllText(statusFile, status);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Acai updater could not write status: {exception.Message}");
        }
    }

    private static string? GetStatusFileArgument(string[] args)
    {
        for (var index = 0; index + 1 < args.Length; index++)
        {
            if (args[index] == "--status-file") return args[index + 1];
        }
        return null;
    }
}
