using System.CommandLine;
using System.Diagnostics;
using System.Text;

namespace Acai.src;

public static class BugReportCommand
{
    private const string NewIssueUrl = "https://github.com/acai-lang/acai-language/issues/new";

    public static Command Create()
    {
        var command = new Command("bugreport", "Prepare a bug report for review on GitHub.");
        command.SetAction(_ => Run());
        return command;
    }

    private static void Run()
    {
        try
        {
            Console.Write("Issue title: ");
            var title = ReadRequiredLine("Title cannot be empty.");

            Console.WriteLine("Describe the problem. Finish by entering an empty line:");
            var descriptionLines = new List<string>();
            while (true)
            {
                var line = Console.ReadLine();
                if (line is null || line.Length == 0) break;
                descriptionLines.Add(line);
            }

            var description = string.Join(Environment.NewLine, descriptionLines).Trim();
            if (description.Length == 0)
                throw new InvalidOperationException("Description cannot be empty.");

            Console.Write("Screenshot/proof file paths (optional; separate multiple paths with ';'): ");
            var proofInput = Console.ReadLine()?.Trim() ?? string.Empty;
            var proofFiles = ParseProofFiles(proofInput);

            Console.WriteLine();
            Console.WriteLine("The report you submit will be public on GitHub.");
            Console.WriteLine("Proof files are not uploaded automatically. They will need to be attached in the browser form.");
            Console.Write($"Open the issue form with {proofFiles.Count} proof file(s) ready to attach? [y/N]: ");
            var confirmation = Console.ReadLine()?.Trim();
            if (!string.Equals(confirmation, "y", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Bug report cancelled; nothing was sent.");
                return;
            }

            var body = BuildIssueBody(description, proofFiles.Count > 0);
            var url = BuildIssueUrl(title, body);
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

            Console.WriteLine("GitHub issue form opened. Review the report, attach any proof files, and submit it on GitHub.");
            if (proofFiles.Count > 0)
                Console.WriteLine($"Attach the {proofFiles.Count} validated local proof file(s) from the locations you entered.");
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Bug report error: {exception.Message}");
        }
    }

    private static string ReadRequiredLine(string errorMessage)
    {
        var value = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(errorMessage);
        return value;
    }

    private static List<string> ParseProofFiles(string input)
    {
        var files = new List<string>();
        foreach (var path in input.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var fullPath = Path.GetFullPath(path);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException("Proof file not found.", fullPath);
            files.Add(fullPath);
        }
        return files;
    }

    private static string BuildIssueBody(string description, bool hasProofFiles)
    {
        var body = new StringBuilder();
        body.AppendLine("## Description");
        body.AppendLine(description);
        body.AppendLine();
        if (hasProofFiles)
        {
            body.AppendLine();
            body.AppendLine("## Proof");
            body.AppendLine("I have screenshot/proof files to attach to this issue.");
        }
        return body.ToString();
    }

    private static string BuildIssueUrl(string title, string body)
    {
        return $"{NewIssueUrl}?title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}";
    }
}
