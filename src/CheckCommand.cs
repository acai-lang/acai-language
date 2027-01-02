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
                return 1;
            }

            try
            {
                var source = File.ReadAllText(file.FullName);
                var tokens = new Lexer(source).Tokenize();

                for (var index = 0; index < tokens.Count; index++)
                {
                    var token = tokens[index];
                    if (token.Type == TokenType.Keyword && token.Value is "then" or "end")
                        throw new InvalidOperationException("Blocks use indentation; remove 'then' and 'end' and indent the block body.");

                    if (token.Type == TokenType.Keyword &&
                        token.Value is "if" or "repeat" or "for" or "make" or "else" or "try" or "catch" or "finally")
                    {
                        var nextLine = index + 1;
                        while (nextLine < tokens.Count && tokens[nextLine].Type != TokenType.NewLine)
                            nextLine++;
                        while (nextLine < tokens.Count && tokens[nextLine].Type == TokenType.NewLine)
                            nextLine++;
                        if (nextLine >= tokens.Count || tokens[nextLine].Type != TokenType.Indent)
                            throw new InvalidOperationException($"Expected an indented body after '{token.Value}'.");
                    }
                }

                var typeErrors = StaticTypeChecker.Analyze(tokens);
                if (typeErrors.Count > 0)
                    throw new InvalidOperationException(string.Join(Environment.NewLine, typeErrors));

                Console.WriteLine($"🔍 [Acai Linter] Analyzing patterns in {file.Name}...");
                Console.WriteLine("✨ Success: Syntax is valid.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"Error: {exception.Message}");
                Console.ResetColor();
                return 1;
            }
        });

        return checkCommand;
    }
}
