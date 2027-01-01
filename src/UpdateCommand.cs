using System.CommandLine;

namespace Acai.src;

class UpdateCommand
{
    public static Command Create()
    {
        var updateCommand = new Command("update", "Checks for and installs updates for the Acai language engine.");

        // FIX: Primary name first (no spaces/commas), then use .Aliases.Add for short flags
        var channelOption = new Option<string?>("--channel")
        {
            Description = "Specify stable or beta. Defaults to the channel of the installed version.",
            HelpName = "channel",
        };
        channelOption.Aliases.Add("-c");
        updateCommand.Options.Add(channelOption);

        updateCommand.SetAction(parseResult =>
        {
            try
            {
                var requestedChannel = parseResult.GetValue(channelOption)?.Trim().ToLowerInvariant();

                if (requestedChannel is not null and not ("stable" or "beta"))
                    throw new ArgumentException("Invalid channel. Choose 'stable' or 'beta'.");

                var versionPath = FindVersionFile();
                if (versionPath is null)
                    throw new FileNotFoundException("Could not find metadata/VERSION. Install Acai with its metadata folder before updating.");

                var localVersion = File.ReadAllText(versionPath).Trim();
                if (string.IsNullOrWhiteSpace(localVersion))
                    throw new InvalidDataException("metadata/VERSION is empty.");

                var channel = requestedChannel ?? (localVersion.Contains("-beta.", StringComparison.OrdinalIgnoreCase) ? "beta" : "stable");
                Console.WriteLine($"Starting Acai updater for channel '{channel}' (installed version {localVersion})...");

                var installDirectory = FindInstallDirectory();

                var updaterSourceDirectory = AppContext.BaseDirectory;
                var updaterName = OperatingSystem.IsWindows() ? "acai.updater.exe" : "acai.updater";
                var updaterSource = Path.Combine(updaterSourceDirectory, updaterName);
                if (!File.Exists(updaterSource))
                    throw new FileNotFoundException($"Bundled updater not found. Expected '{updaterName}' in {updaterSourceDirectory}.");

                var updateRoot = GetUserUpdateDirectory();
                var handoffDirectory = Path.Combine(updateRoot, "handoff-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(handoffDirectory);
                foreach (var directory in Directory.EnumerateDirectories(updaterSourceDirectory, "*", SearchOption.AllDirectories))
                {
                    var relativeDirectory = Path.GetRelativePath(updaterSourceDirectory, directory);
                    Directory.CreateDirectory(Path.Combine(handoffDirectory, relativeDirectory));
                }

                foreach (var file in Directory.EnumerateFiles(updaterSourceDirectory, "*", SearchOption.AllDirectories))
                {
                    var relativePath = Path.GetRelativePath(updaterSourceDirectory, file);
                    var handoffFile = Path.Combine(handoffDirectory, relativePath);
                    Directory.CreateDirectory(Path.GetDirectoryName(handoffFile)!);
                    File.Copy(file, handoffFile, overwrite: true);
                    if (!OperatingSystem.IsWindows())
                        File.SetUnixFileMode(handoffFile, File.GetUnixFileMode(file));
                }

                var updaterCopy = Path.Combine(handoffDirectory, Path.GetFileName(updaterSource));
                var statusFile = Path.Combine(handoffDirectory, "status.txt");
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(updaterCopy,
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                        UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                        UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                }

                var startInfo = new System.Diagnostics.ProcessStartInfo(updaterCopy)
                {
                    UseShellExecute = false,
                    WorkingDirectory = handoffDirectory,
                };
                startInfo.ArgumentList.Add("--wait-pid");
                startInfo.ArgumentList.Add(Environment.ProcessId.ToString());
                startInfo.ArgumentList.Add("--install-dir");
                startInfo.ArgumentList.Add(installDirectory);
                startInfo.ArgumentList.Add("--status-file");
                startInfo.ArgumentList.Add(statusFile);
                if (requestedChannel is not null)
                {
                    startInfo.ArgumentList.Add("--channel");
                    startInfo.ArgumentList.Add(channel);
                }

                var updaterProcess = System.Diagnostics.Process.Start(startInfo);
                if (updaterProcess is null)
                    throw new InvalidOperationException("Could not start the temporary updater process.");

                string? status = null;
                for (var attempt = 0; attempt < 100 && status is null; attempt++)
                {
                    if (File.Exists(statusFile))
                        status = File.ReadAllText(statusFile).Trim();
                    if (status is null)
                        Thread.Sleep(100);
                }

                if (status?.StartsWith("up-to-date:", StringComparison.OrdinalIgnoreCase) == true)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"Acai is already on the newest version ({status["up-to-date:".Length..]}).");
                    Console.ResetColor();
                }
                else if (status?.StartsWith("update-ready:", StringComparison.OrdinalIgnoreCase) == true)
                {
                    Console.WriteLine($"Update found ({status["update-ready:".Length..]}). Acai will now exit so installed files can be replaced.");
                }
                else if (status?.StartsWith("error:", StringComparison.OrdinalIgnoreCase) == true)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine(status["error:".Length..]);
                    Console.ResetColor();
                }
                else
                {
                    Console.WriteLine("Updater started, but it has not reported status yet.");
                }
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"Update error: {exception.Message}");
            }
        });

        return updateCommand;
    }
    private static string? FindVersionFile()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                var path = Path.Combine(directory.FullName, "metadata", "VERSION");
                if (File.Exists(path)) return path;
                directory = directory.Parent;
            }
        }
        return null;
    }

    private static string GetUserUpdateDirectory()
    {
        if (OperatingSystem.IsWindows())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Acai", "update");
        if (OperatingSystem.IsMacOS())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Library", "Application Support", "Acai", "update");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), ".local", "share", "Acai", "update");
    }

    private static string FindInstallDirectory()
    {
        var versionPath = FindVersionFile();
        if (versionPath is not null)
        {
            var metadataDirectory = Directory.GetParent(versionPath)?.FullName;
            if (metadataDirectory is not null)
            {
                var root = Directory.GetParent(metadataDirectory)?.FullName;
                if (root is not null)
                    return root;
            }
        }

        return AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}
