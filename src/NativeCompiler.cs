using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Acai.src;

public sealed class NativeCompiler
{
    private readonly List<Token> _tokens;
    private readonly HashSet<string> _variables = new(StringComparer.OrdinalIgnoreCase);
    private readonly StringBuilder _body = new();
    private int _position;
    private int _indent;

    private NativeCompiler(IReadOnlyList<Token> tokens)
    {
        _tokens = tokens.Where(token => token.Type != TokenType.Unknown).ToList();
        for (var index = 0; index + 1 < _tokens.Count; index++)
        {
            if (IsKeyword(_tokens[index], "set") && _tokens[index + 1].Type == TokenType.Identifier)
                _variables.Add(_tokens[index + 1].Value);
            if (IsKeyword(_tokens[index], "for") && _tokens[index + 1].Type == TokenType.Identifier)
                _variables.Add(_tokens[index + 1].Value);
        }
    }

    public static string GenerateC(string source)
    {
        var tokens = new Lexer(source).Tokenize();
        ValidateNativeFeatureSupport(tokens);
        var compiler = new NativeCompiler(tokens);
        compiler.ParseBlock();
        return compiler.BuildCSource();
    }

    private static void ValidateNativeFeatureSupport(IReadOnlyList<Token> tokens)
    {
        foreach (var token in tokens)
        {
            var unsupported = token.Type == TokenType.Keyword &&
                token.Value is "and" or "or" or "not" or "null" or "try" or "catch" or "finally";
            unsupported |= token.Type == TokenType.Operator && token.Value is "%" or "^" or "**" or "[" or "]";
            unsupported |= token.Type == TokenType.Operator && token.Value is "{" or "}";
            if (unsupported)
                throw new InvalidOperationException($"Native compilation does not support '{token.Value}' yet. Use the interpreter to run this program.");
        }

        for (var index = 0; index < tokens.Count; index++)
        {
            if (IsKeyword(tokens[index], "for") && index + 2 < tokens.Count &&
                tokens[index + 2].Type == TokenType.Keyword && tokens[index + 2].Value == "in")
                throw new InvalidOperationException("Native compilation does not support for-each loops yet. Use the interpreter to run this program.");
            if (IsKeyword(tokens[index], "set") && index + 2 < tokens.Count &&
                tokens[index + 2].Type == TokenType.Operator && tokens[index + 2].Value == ":")
                throw new InvalidOperationException("Native compilation does not support type annotations yet. Use the interpreter to run this program.");
        }
    }

    public static async Task CompileAsync(string sourcePath, string outputPath, string? compilerPath = null, string? linkArguments = null)
    {
        var source = await File.ReadAllTextAsync(sourcePath);
        var cSource = GenerateC(source);
        var fullOutput = Path.GetFullPath(outputPath);
        var outputDirectory = Path.GetDirectoryName(fullOutput)!;
        Directory.CreateDirectory(outputDirectory);

        var cPath = Path.ChangeExtension(fullOutput, ".c");
        var objectPath = Path.ChangeExtension(fullOutput, OperatingSystem.IsWindows() ? ".obj" : ".o");
        await File.WriteAllTextAsync(cPath, cSource, new UTF8Encoding(false));

        var compilerOverride = compilerPath ?? Environment.GetEnvironmentVariable("CC");
        var bundledTcc = string.IsNullOrWhiteSpace(compilerOverride) ? FindBundledTcc() : null;
        compilerPath = compilerOverride ?? bundledTcc?.Executable ?? (OperatingSystem.IsWindows() ? "cl" : "cc");
        var isTcc = Path.GetFileNameWithoutExtension(compilerPath).Contains("tcc", StringComparison.OrdinalIgnoreCase);
        var isMsvc = !isTcc && OperatingSystem.IsWindows() && Path.GetFileNameWithoutExtension(compilerPath)
            .Equals("cl", StringComparison.OrdinalIgnoreCase);

        var compile = new ProcessStartInfo(compilerPath) { UseShellExecute = false };
        if (isTcc && bundledTcc is not null)
            AddTccSearchPaths(compile, bundledTcc.Value.Root);
        if (isMsvc)
        {
            compile.ArgumentList.Add("/nologo");
            compile.ArgumentList.Add("/c");
            compile.ArgumentList.Add(cPath);
            compile.ArgumentList.Add($"/Fo{objectPath}");
        }
        else
        {
            if (!isTcc)
            {
                compile.ArgumentList.Add("-std=c11");
                compile.ArgumentList.Add("-O2");
            }
            compile.ArgumentList.Add("-c");
            compile.ArgumentList.Add(cPath);
            compile.ArgumentList.Add("-o");
            compile.ArgumentList.Add(objectPath);
        }

        await RunProcessAsync(compile, "C compilation");

        var link = new ProcessStartInfo(compilerPath) { UseShellExecute = false };
        if (isTcc && bundledTcc is not null)
            AddTccSearchPaths(link, bundledTcc.Value.Root);
        if (isMsvc)
        {
            link.ArgumentList.Add("/nologo");
            link.ArgumentList.Add(objectPath);
            link.ArgumentList.Add($"/Fe:{fullOutput}");
            link.ArgumentList.Add("/link");
        }
        else
        {
            link.ArgumentList.Add(objectPath);
            link.ArgumentList.Add("-o");
            link.ArgumentList.Add(fullOutput);
        }

        foreach (var argument in SplitArguments(linkArguments))
            link.ArgumentList.Add(argument);

        await RunProcessAsync(link, "native linking");
        Console.WriteLine($"Compiled executable: {fullOutput}");
        Console.WriteLine($"Object file: {objectPath}");
    }

    private static (string Executable, string Root)? FindBundledTcc()
    {
        var platformDirectory = OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsLinux() ? "linux" : null;
        if (platformDirectory is null)
            return null;

        var executableName = OperatingSystem.IsWindows() ? "tcc.exe" : "tcc";
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                roots.Add(directory.FullName);
                directory = directory.Parent;
            }
        }

        foreach (var root in roots)
        {
            foreach (var relative in new[]
            {
                Path.Combine("tools", "tcc", platformDirectory),
                Path.Combine("tools", "toolchains", "tcc", platformDirectory),
            })
            {
                var tccRoot = Path.Combine(root, relative);
                var executable = Path.Combine(tccRoot, executableName);
                if (File.Exists(executable) &&
                    Directory.Exists(Path.Combine(tccRoot, "include")) &&
                    Directory.Exists(Path.Combine(tccRoot, "lib")))
                    return (executable, tccRoot);
            }
        }

        return null;
    }

    private static void AddTccSearchPaths(ProcessStartInfo startInfo, string tccRoot)
    {
        startInfo.ArgumentList.Add("-B" + tccRoot);
        startInfo.ArgumentList.Add("-I");
        startInfo.ArgumentList.Add(Path.Combine(tccRoot, "include"));
        startInfo.ArgumentList.Add("-L");
        startInfo.ArgumentList.Add(Path.Combine(tccRoot, "lib"));
        if (OperatingSystem.IsLinux())
        {
            startInfo.ArgumentList.Add("-I");
            startInfo.ArgumentList.Add(Path.Combine(tccRoot, "lib", "tcc", "include"));
            startInfo.ArgumentList.Add("-L");
            startInfo.ArgumentList.Add(Path.Combine(tccRoot, "lib", "tcc"));
        }
    }

    private static async Task RunProcessAsync(ProcessStartInfo startInfo, string phase)
    {
        using var process = new Process { StartInfo = startInfo };
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        try
        {
            process.Start();
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new InvalidOperationException($"Could not start native compiler '{startInfo.FileName}'. Acai searches for its bundled TCC first; set CC or pass --cc to use another C toolchain. {exception.Message}", exception);
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        if (stdout.Length > 0) Console.Write(stdout);
        if (stderr.Length > 0) Console.Error.Write(stderr);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"The {phase} failed with exit code {process.ExitCode}.");
    }

    private void ParseBlock(bool stopAtElseOrEnd = false)
    {
        while (!AtEnd())
        {
            if (Match(TokenType.NewLine)) continue;
            if (Match(TokenType.Dedent))
            {
                if (stopAtElseOrEnd) return;
                throw Error("Unexpected dedent without a matching indented block.");
            }

            if (MatchKeyword("show"))
            {
                Emit($"acai_show({ParseExpression()});");
            }
            else if (MatchKeyword("set"))
            {
                var variable = Consume(TokenType.Identifier, "Expected a variable name after 'set'.").Value;
                if (!MatchKeyword("to") && !MatchOperator("="))
                    throw Error("Expected 'to' or '=' after the variable name.");
                Emit($"v_{Mangle(variable)} = {ParseExpression()};");
            }
            else if (MatchKeyword("if"))
            {
                ParseIf();
            }
            else if (MatchKeyword("repeat"))
            {
                ParseRepeat();
            }
            else if (MatchKeyword("for"))
            {
                ParseFor();
            }
            else
            {
                var token = Current();
                throw Error($"Native compilation does not support statement '{token.Value}' yet. The interpreter remains available for this program.");
            }
        }

        if (stopAtElseOrEnd)
            throw Error("Unterminated indented block.");
    }

    private void ParseIf()
    {
        var condition = ParseExpression();
        Consume(TokenType.NewLine, "Expected a newline after if condition.");
        while (Match(TokenType.NewLine)) { }
        Consume(TokenType.Indent, "Expected an indented if block.");
        Emit($"if (acai_truth({condition})) {{");
        _indent++;
        ParseBlock(stopAtElseOrEnd: true);
        _indent--;

        if (MatchKeyword("else"))
        {
            if (MatchKeyword("if"))
            {
                Emit("} else {");
                _indent++;
                ParseIf();
                _indent--;
                Emit("}");
                return;
            }

            Emit("} else {");
            _indent++;
            Consume(TokenType.NewLine, "Expected a newline after 'else'.");
            while (Match(TokenType.NewLine)) { }
            Consume(TokenType.Indent, "Expected an indented else block.");
            ParseBlock(stopAtElseOrEnd: true);
            _indent--;
            Emit("}");
            return;
        }

        Emit("}");
    }

    private void ParseRepeat()
    {
        var isWhile = MatchKeyword("while");
        var isUntil = !isWhile && MatchKeyword("until");
        if (!isWhile && !isUntil)
            throw Error("Expected 'while' or 'until' after 'repeat'.");

        var condition = ParseExpression();
        Consume(TokenType.NewLine, "Expected a newline after repeat condition.");
        while (Match(TokenType.NewLine)) { }
        Consume(TokenType.Indent, "Expected an indented repeat block.");
        Emit(isWhile ? $"while (acai_truth({condition})) {{" : $"while (!acai_truth({condition})) {{");
        _indent++;
        ParseBlock(stopAtElseOrEnd: true);
        _indent--;
        Emit("}");
    }

    private void ParseFor()
    {
        var variable = Consume(TokenType.Identifier, "Expected loop variable after 'for'.").Value;
        ConsumeKeyword("from", "Expected 'from' after loop variable.");
        var start = ParseExpression();
        ConsumeKeyword("to", "Expected 'to' after loop start value.");
        var finish = ParseExpression();
        var step = MatchKeyword("step") ? ParseExpression() : "acai_num(1)";
        Consume(TokenType.NewLine, "Expected a newline after for range.");
        while (Match(TokenType.NewLine)) { }
        Consume(TokenType.Indent, "Expected an indented for block.");

        var cVariable = $"v_{Mangle(variable)}";
        var loopId = _position;
        Emit("{");
        _indent++;
        Emit($"AcaiValue acai_start_{loopId} = {start};");
        Emit($"AcaiValue acai_end_{loopId} = {finish};");
        Emit($"AcaiValue acai_step_{loopId} = acai_normalize_step({step});");
        Emit($"for ({cVariable} = acai_start_{loopId}; acai_for_continue({cVariable}, acai_end_{loopId}, acai_step_{loopId}); {cVariable} = acai_add({cVariable}, acai_step_{loopId})) {{");
        _indent++;
        ParseBlock(stopAtElseOrEnd: true);
        _indent--;
        Emit("}");
        _indent--;
        Emit("}");
    }

    private string ParseExpression() => ParseEquality();

    private string ParseEquality()
    {
        var left = ParseComparison();
        while (MatchOperator("==") || MatchOperator("!="))
        {
            var op = Previous().Value;
            left = $"acai_eq({left}, {ParseComparison()}, {(op == "==" ? 1 : 0)})";
        }
        return left;
    }

    private string ParseComparison()
    {
        var left = ParseTerm();
        while (MatchOperator("<") || MatchOperator("<=") || MatchOperator(">") || MatchOperator(">="))
        {
            var op = Previous().Value;
            left = $"acai_compare({left}, {ParseTerm()}, {CString(op)})";
        }
        return left;
    }

    private string ParseTerm()
    {
        var left = ParseFactor();
        while (MatchOperator("+") || MatchOperator("-"))
        {
            var op = Previous().Value;
            left = $"acai_{(op == "+" ? "add" : "sub")}({left}, {ParseFactor()})";
        }
        return left;
    }

    private string ParseFactor()
    {
        var left = ParseUnary();
        while (MatchOperator("*") || MatchOperator("/"))
        {
            var op = Previous().Value;
            left = $"acai_{(op == "*" ? "mul" : "div")}({left}, {ParseUnary()})";
        }
        return left;
    }

    private string ParseUnary()
    {
        if (MatchOperator("-")) return $"acai_neg({ParseUnary()})";
        return ParsePrimary();
    }

    private string ParsePrimary()
    {
        if (Match(TokenType.Number))
        {
            var value = double.Parse(Previous().Value, CultureInfo.InvariantCulture);
            return $"acai_num({value.ToString("R", CultureInfo.InvariantCulture)})";
        }
        if (Match(TokenType.String))
        {
            var token = Previous();
            return token.IsRaw ? $"acai_str({CString(token.Value)})" : EmitInterpolated(token.Value);
        }
        if (MatchKeyword("true")) return "acai_bool(1)";
        if (MatchKeyword("false")) return "acai_bool(0)";
        if (MatchOperator("("))
        {
            var value = ParseExpression();
            ConsumeOperator(")", "Expected ')' after expression.");
            return value;
        }
        if (MatchKeyword("call"))
        {
            var functionName = Consume(TokenType.Identifier, "Expected function name after 'call'.").Value;
            if (!functionName.Equals("input", StringComparison.OrdinalIgnoreCase))
                throw Error($"Native compilation currently supports only the built-in call input(...), not '{functionName}'.");
            ConsumeOperator("(", "Expected '(' after input.");
            var prompt = CheckOperator(")") ? "acai_str(\"\")" : ParseExpression();
            ConsumeOperator(")", "Expected ')' after input prompt.");
            return $"acai_input({prompt})";
        }
        if (Match(TokenType.Identifier))
        {
            var name = Previous().Value;
            if (CheckOperator("."))
                throw Error("Native compilation does not support object properties yet.");
            return $"v_{Mangle(name)}";
        }
        throw Error($"Expected an expression, got '{Current().Value}'.");
    }

    private string EmitInterpolated(string template)
    {
        var matches = Regex.Matches(template, @"\{([A-Za-z_][A-Za-z0-9_]*)\}");
        if (matches.Count == 0) return $"acai_str({CString(template)})";

        var segments = new List<string>();
        var names = new List<string>();
        var values = new List<string>();
        var cursor = 0;
        foreach (Match match in matches)
        {
            if (match.Index > cursor) segments.Add(CString(template[cursor..match.Index]));
            names.Add(CString(match.Groups[1].Value));
            values.Add($"v_{Mangle(match.Groups[1].Value)}");
            cursor = match.Index + match.Length;
        }
        if (cursor < template.Length) segments.Add(CString(template[cursor..]));

        var namesArray = names.Count == 0 ? "NULL" : $"(const char*[]){{{string.Join(",", names)}}}";
        var valuesArray = values.Count == 0 ? "NULL" : $"(AcaiValue[]){{{string.Join(",", values)}}}";
        var pieces = segments.Count == 0 ? "NULL" : $"(const char*[]){{{string.Join(",", segments)}}}";
        return $"acai_interpolate({CString(template)}, {namesArray}, {valuesArray}, {pieces}, {names.Count}, {segments.Count})";
    }

    private string BuildCSource()
    {
        var declarations = string.Join("\n", _variables.Select(name => $"    AcaiValue v_{Mangle(name)} = acai_num(0);"));
        return RuntimeSource + "\nint main(void) {\n" + declarations + "\n" + _body + "    return 0;\n}\n";
    }

    private static readonly string RuntimeSource = """
        #include <stdio.h>
        #include <stdlib.h>
        #include <string.h>
        #include <math.h>
        typedef struct { double number; const char *text; int kind; } AcaiValue;
        static AcaiValue acai_num(double n) { return (AcaiValue){n, NULL, 0}; }
        static AcaiValue acai_str(const char *s) { return (AcaiValue){0, s ? s : "", 1}; }
        static AcaiValue acai_bool(int b) { return (AcaiValue){b ? 1.0 : 0.0, NULL, 2}; }
        static const char *acai_text(AcaiValue v) {
            if (v.kind == 1) return v.text ? v.text : "";
            char *buffer = (char *)malloc(64); if (!buffer) return "";
            if (v.kind == 2) snprintf(buffer, 64, "%s", v.number != 0 ? "true" : "false");
            else snprintf(buffer, 64, "%.15g", v.number);
            return buffer;
        }
        static AcaiValue acai_add(AcaiValue a, AcaiValue b) {
            if (a.kind == 1 || b.kind == 1) {
                const char *x = acai_text(a), *y = acai_text(b);
                size_t n = strlen(x) + strlen(y) + 1; char *s = (char *)malloc(n);
                if (!s) return acai_str(""); snprintf(s, n, "%s%s", x, y); return acai_str(s);
            }
            return acai_num(a.number + b.number);
        }
        static AcaiValue acai_sub(AcaiValue a, AcaiValue b) { return acai_num(a.number - b.number); }
        static AcaiValue acai_mul(AcaiValue a, AcaiValue b) { return acai_num(a.number * b.number); }
        static AcaiValue acai_div(AcaiValue a, AcaiValue b) { return acai_num(b.number == 0 ? 0 : a.number / b.number); }
        static AcaiValue acai_neg(AcaiValue a) { return acai_num(-a.number); }
        static int acai_truth(AcaiValue v) { return v.kind == 1 ? v.text && v.text[0] != '\0' : v.number != 0; }
        static AcaiValue acai_eq(AcaiValue a, AcaiValue b, int equal) {
            int same = (a.kind == 1 || b.kind == 1) ? strcmp(acai_text(a), acai_text(b)) == 0 : a.number == b.number;
            return acai_bool(equal ? same : !same);
        }
        static AcaiValue acai_compare(AcaiValue a, AcaiValue b, const char *op) {
            int result = 0;
            if (a.kind == 1 || b.kind == 1) {
                int c = strcmp(acai_text(a), acai_text(b));
                result = strcmp(op, "<") == 0 ? c < 0 : strcmp(op, "<=") == 0 ? c <= 0 : strcmp(op, ">") == 0 ? c > 0 : c >= 0;
            } else result = strcmp(op, "<") == 0 ? a.number < b.number : strcmp(op, "<=") == 0 ? a.number <= b.number : strcmp(op, ">") == 0 ? a.number > b.number : a.number >= b.number;
            return acai_bool(result);
        }
        static void acai_show(AcaiValue v) { if (v.kind == 1) puts(v.text ? v.text : ""); else if (v.kind == 2) puts(v.number ? "true" : "false"); else printf("%.15g\n", v.number); }
        static AcaiValue acai_input(AcaiValue prompt) {
            acai_show_prompt: ;
            if (prompt.kind == 1) fputs(prompt.text, stdout); else if (prompt.number != 0) fputs(acai_text(prompt), stdout);
            fflush(stdout); char *buffer = (char *)malloc(4096); if (!buffer) return acai_str("");
            if (!fgets(buffer, 4096, stdin)) return acai_str("");
            size_t n = strlen(buffer); if (n && buffer[n - 1] == '\n') buffer[n - 1] = '\0';
            return acai_str(buffer);
        }
        static int acai_for_continue(AcaiValue current, AcaiValue end, AcaiValue step) {
            return step.number >= 0 ? current.number <= end.number : current.number >= end.number;
        }
        static AcaiValue acai_normalize_step(AcaiValue step) { return step.number == 0 ? acai_num(1) : step; }
        static AcaiValue acai_interpolate(const char *templ, const char **names, AcaiValue *values, const char **pieces, int count, int pieceCount) {
            (void)pieces; (void)pieceCount;
            size_t cap = strlen(templ) + 1; char *out = (char *)malloc(cap); if (!out) return acai_str(""); out[0] = '\0';
            const char *p = templ;
            while (*p) {
                if (*p == '{') {
                    const char *end = strchr(p + 1, '}');
                    if (end) {
                        size_t len = (size_t)(end - p - 1); int found = -1;
                        for (int i = 0; i < count; i++) if (strlen(names[i]) == len && strncmp(names[i], p + 1, len) == 0) { found = i; break; }
                        if (found >= 0) {
                            const char *text = acai_text(values[found]); size_t add = strlen(text);
                            char *next = (char *)realloc(out, strlen(out) + add + strlen(end + 1) + 1); if (!next) return acai_str(out); out = next; strcat(out, text); p = end + 1; continue;
                        }
                    }
                }
                size_t used = strlen(out); char *next = (char *)realloc(out, used + 2); if (!next) return acai_str(out); out = next; out[used] = *p++; out[used + 1] = '\0';
            }
            return acai_str(out);
        }
        """;

    private static IEnumerable<string> SplitArguments(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) yield break;
        foreach (Match match in Regex.Matches(value, "(?:\\\"([^\\\"]*)\\\"|(\\S+))"))
            yield return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
    }

    private static string CString(string value)
    {
        var builder = new StringBuilder("\"");
        foreach (var c in value)
        {
            builder.Append(c switch
            {
                '\\' => "\\\\",
                '"' => "\\\"",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                '\0' => "\\0",
                _ => c.ToString()
            });
        }
        return builder.Append('"').ToString();
    }

    private void Emit(string statement) => _body.Append(' ', _indent * 4).AppendLine(statement);
    private bool AtEnd() => _position >= _tokens.Count;
    private Token Current() => AtEnd() ? new Token(TokenType.Unknown, "<end>") : _tokens[_position];
    private Token Previous() => _tokens[_position - 1];
    private bool Match(TokenType type) { if (AtEnd() || Current().Type != type) return false; _position++; return true; }
    private bool MatchKeyword(string keyword) { if (!CheckKeyword(keyword)) return false; _position++; return true; }
    private bool MatchOperator(string op) { if (!CheckOperator(op)) return false; _position++; return true; }
    private bool CheckKeyword(string keyword) => !AtEnd() && IsKeyword(Current(), keyword);
    private bool CheckOperator(string op) => !AtEnd() && Current().Type == TokenType.Operator && Current().Value == op;
    private Token Consume(TokenType type, string message) { if (Match(type)) return Previous(); throw Error(message); }
    private void ConsumeKeyword(string keyword, string message) { if (!MatchKeyword(keyword)) throw Error(message); }
    private void ConsumeOperator(string op, string message) { if (!MatchOperator(op)) throw Error(message); }
    private InvalidOperationException Error(string message) => new($"Native compiler at token {_position}: {message}");
    private static bool IsKeyword(Token token, string keyword) => token.Type == TokenType.Keyword && token.Value.Equals(keyword, StringComparison.OrdinalIgnoreCase);
    private static string Mangle(string name) => Regex.Replace(name, "[^A-Za-z0-9_]", "_");
}
