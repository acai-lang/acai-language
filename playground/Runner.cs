using System.Text;
using Acai.src;

namespace Acai.Playground.Runtime;

public static class Runner
{
    public static string Run(string source, string input)
    {
        using var output = new StringWriter();
        try
        {
            var tokens = new Lexer(source).Tokenize();
            var parser = new Parser(tokens, maxExecutionSteps: 50_000, maxParserDepth: 128, output: output, input: new StringReader(input));
            parser.ParseAndExecute();
            return $"{Convert.ToBase64String(Encoding.UTF8.GetBytes(output.ToString()))}.";
        }
        catch (Exception exception)
        {
            return $"{Convert.ToBase64String(Encoding.UTF8.GetBytes(output.ToString()))}.{Convert.ToBase64String(Encoding.UTF8.GetBytes(exception.Message))}";
        }
    }
}
