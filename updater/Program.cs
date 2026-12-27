using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;

return await AcaiUpdater.RunAsync(args);

internal static class AcaiUpdater
{
    private const string MatrixUrl = "https://raw.githubusercontent.com/acai-lang/acai-language/refs/heads/main/upgrade-matrix.txt";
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
            await WaitForParentExitAsync(parentPid);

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
            var assetName = GetAssetName();
            var assetUrl = $"https://github.com/{Owner}/{Repository}/releases/download/{Uri.EscapeDataString(targetVersion)}/{assetName}";
            if (string.Equals(currentVersion, targetVersion, StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine($"Acai {currentVersion} is already up to date on {channel}.");
                return 0;
            }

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
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Acai updater error: {exception.Message}");
            return 1;
        }
    }

    private static Dictionary<string, string> ParseArguments(string[] args)
    {
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < args.Length; index++)
        {
            if (args[index] is not ("--wait-pid" or "--install-dir" or "--channel"))
                throw new ArgumentException($"Unknown argument '{args[index]}'.");
            if (++index >= args.Length)
                throw new ArgumentException($"Missing value for '{args[index - 1]}'.");
            options[args[index - 1][2..]] = args[index];
        }
        if (!options.ContainsKey("wait-pid") || !options.ContainsKey("install-dir"))
            throw new ArgumentException("Usage: Acai.Updater --wait-pid <pid> --install-dir <path> [--channel stable|beta]");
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
        response.EnsureSuccessStatusCode();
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
            return "Acai-windows-x64.exe";
        if (OperatingSystem.IsLinux() && RuntimeInformation.OSArchitecture == Architecture.X64)
            return "Acai-linux-x64.tar.gz";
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

            var stagedExe = Directory.GetFiles(stagingDirectory, "Acai", SearchOption.AllDirectories).FirstOrDefault()
                ?? Directory.GetFiles(stagingDirectory, "acai", SearchOption.AllDirectories).FirstOrDefault();
            if (stagedExe is null)
                throw new InvalidDataException("The Linux package did not contain an Acai executable.");

            var payloadRoot = Path.GetDirectoryName(stagedExe)!;
            await CopyDirectoryAsync(payloadRoot, installDirectory);
            var installedVersion = Path.Combine(installDirectory, "metadata", "VERSION");
            if (!File.Exists(installedVersion) || !string.Equals((await File.ReadAllTextAsync(installedVersion)).Trim(), targetVersion, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The extracted package did not install the expected version metadata.");

            var executablePath = Path.Combine(installDirectory, Path.GetFileName(stagedExe));
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(executablePath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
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
        }
    }
}
