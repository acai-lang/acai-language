using System.CommandLine;
using System.IO;

namespace Acai.src;

public static class CheckCommand
{
    public static Command Create()
    {
        var checkCommand = new Command("check", "Performs static analysis on your Acai file without executing it.");

        var fileArgument = new Argument<FileInfo>("file")
        {
            Description = "The path to the .acai file to check"
        };
        checkCommand.Arguments.Add(fileArgument);

        checkCommand.SetAction(parseResult =>
        {
            var file = parseResult.GetValue(fileArgument);

            if (file is not { Exists: true })
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"Error: Target file '{file?.FullName}' could not be resolved.");
                Console.ResetColor();
                return;
            }

            try
            {
                var source = File.ReadAllText(file.FullName);
                var tokens = new Lexer(source).Tokenize();

                var depth = 0;
                foreach (var token in tokens)
                {
                    if (token.Type == TokenType.Keyword &&
                        token.Value is "if" or "repeat" or "for" or "make")
                        depth++;
                    else if (token.Type == TokenType.Keyword && token.Value == "end")
                    {
                        if (depth == 0)
                            throw new InvalidOperationException("Unexpected 'end' without a matching block.");
                        depth--;
                    }
                }

                if (depth != 0)
                    throw new InvalidOperationException($"{depth} control block(s) are missing a matching 'end'.");

                Console.WriteLine($"🔍 [Acai Linter] Analyzing patterns in {file.Name}...");
                Console.WriteLine("✨ Success: Syntax is valid.");
            }
            catch (Exception exception)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"Error: {exception.Message}");
                Console.ResetColor();
            }
        });

        return checkCommand;
    }
}
