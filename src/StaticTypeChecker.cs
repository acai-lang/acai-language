namespace Acai.src;

public static class StaticTypeChecker
{
    private sealed record ParameterType(string? TypeName, bool IsRequired);
    private sealed record FunctionType(IReadOnlyList<ParameterType> Parameters, string? ReturnType);

    public static IReadOnlyList<string> Analyze(IReadOnlyList<Token> tokens)
    {
        var functions = CollectFunctionTypes(tokens);
        var knownTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        var line = new List<Token>();
        var lineNumber = 1;

        foreach (var token in tokens)
        {
            if (token.Type == TokenType.NewLine)
            {
                CheckLine(line, lineNumber, knownTypes, functions, errors);
                CheckCalls(line, lineNumber, knownTypes, functions, errors);
                CheckFunctionSignature(line, lineNumber, errors);
                line.Clear();
                lineNumber++;
            }
            else if (token.Type is not (TokenType.Indent or TokenType.Dedent))
            {
                line.Add(token);
            }
        }
        CheckLine(line, lineNumber, knownTypes, functions, errors);
        CheckCalls(line, lineNumber, knownTypes, functions, errors);
        CheckFunctionSignature(line, lineNumber, errors);
        return errors;
    }

    private static void CheckFunctionSignature(IReadOnlyList<Token> line, int lineNumber, ICollection<string> errors)
    {
        if (line.Count < 4 ||
            line[0].Type != TokenType.Keyword || line[0].Value != "make" ||
            line[1].Type != TokenType.Keyword || line[1].Value != "function")
            return;

        var open = -1;
        for (var index = 3; index < line.Count; index++)
        {
            if (line[index].Type == TokenType.Operator && line[index].Value == "(")
            {
                open = index;
                break;
            }
        }
        var close = open < 0 ? -1 : FindMatchingDelimiter(line, open, "(", ")");
        if (close < 0)
            return;

        foreach (var parameter in SplitArguments(line, open + 1, close))
        {
            var colon = parameter.FindIndex(token => token.Type == TokenType.Operator && token.Value == ":");
            if (colon >= 0 && colon + 1 < parameter.Count &&
                !IsKnownType(parameter[colon + 1].Value.ToLowerInvariant()))
                errors.Add($"Line {lineNumber}: Unknown parameter type '{parameter[colon + 1].Value}'.");
        }

        if (close + 2 < line.Count &&
            line[close + 1].Type == TokenType.Operator && line[close + 1].Value == ":" &&
            !IsKnownType(line[close + 2].Value.ToLowerInvariant()))
            errors.Add($"Line {lineNumber}: Unknown return type '{line[close + 2].Value}'.");
    }

    private static Dictionary<string, FunctionType> CollectFunctionTypes(IReadOnlyList<Token> tokens)
    {
        var functions = new Dictionary<string, FunctionType>(StringComparer.OrdinalIgnoreCase);
        var line = new List<Token>();
        foreach (var token in tokens.Append(new Token(TokenType.NewLine, "\n")))
        {
            if (token.Type == TokenType.NewLine)
            {
                if (line.Count >= 5 &&
                    line[0].Type == TokenType.Keyword && line[0].Value == "make" &&
                    line[1].Type == TokenType.Keyword && line[1].Value == "function" &&
                    line[2].Type == TokenType.Identifier)
                {
                    var open = line.FindIndex(3, candidate => candidate.Type == TokenType.Operator && candidate.Value == "(");
                    var close = open < 0 ? -1 : FindMatchingDelimiter(line, open, "(", ")");
                    if (open >= 0 && close >= 0)
                    {
                        var parameters = SplitArguments(line, open + 1, close)
                            .Where(segment => segment.Count > 0)
                            .Select(segment =>
                            {
                                var colon = segment.FindIndex(candidate => candidate.Type == TokenType.Operator && candidate.Value == ":");
                                var equals = segment.FindIndex(candidate => candidate.Type == TokenType.Operator && candidate.Value == "=");
                                var typeName = colon >= 0 && colon + 1 < segment.Count ? segment[colon + 1].Value.ToLowerInvariant() : null;
                                return new ParameterType(typeName, equals < 0);
                            })
                            .ToArray();
                        string? returnType = close + 2 < line.Count &&
                            line[close + 1].Type == TokenType.Operator && line[close + 1].Value == ":" &&
                            IsTypeNameToken(line[close + 2])
                                ? line[close + 2].Value.ToLowerInvariant()
                                : null;
                        functions[line[2].Value] = new FunctionType(parameters, returnType);
                    }
                }
                line.Clear();
            }
            else if (token.Type is not (TokenType.Indent or TokenType.Dedent))
            {
                line.Add(token);
            }
        }
        return functions;
    }

    private static void CheckLine(
        IReadOnlyList<Token> tokens,
        int lineNumber,
        Dictionary<string, string> knownTypes,
        IReadOnlyDictionary<string, FunctionType> functions,
        ICollection<string> errors)
    {
        if (tokens.Count < 3 || tokens[0].Type != TokenType.Keyword || tokens[0].Value != "set")
            return;

        var name = tokens[1].Value;
        var index = 2;
        string? declaredType = null;
        if (tokens[index].Type == TokenType.Operator && tokens[index].Value == ":")
        {
            if (++index >= tokens.Count || !IsTypeNameToken(tokens[index]))
                return;
            declaredType = tokens[index++].Value.ToLowerInvariant();
        }

        if (index >= tokens.Count ||
            (tokens[index].Type != TokenType.Keyword || tokens[index].Value != "to") &&
            (tokens[index].Type != TokenType.Operator || tokens[index].Value != "="))
            return;

        var valueTokens = tokens.Skip(index + 1).ToArray();
        var valueType = InferType(valueTokens, knownTypes, functions);
        if (declaredType is not null && !IsKnownType(declaredType))
        {
            errors.Add($"Line {lineNumber}: Unknown type '{declaredType}'.");
            return;
        }

        var expectedType = declaredType;
        if (expectedType is null && knownTypes.TryGetValue(name, out var priorType))
            expectedType = priorType;

        if (expectedType is not null && valueType is not null && !AreCompatible(expectedType, valueType))
            errors.Add($"Line {lineNumber}: Type mismatch for '{name}': expected {expectedType}, received {valueType}.");

        if (declaredType is not null)
            knownTypes[name] = declaredType;
        else if (valueType is not null && !knownTypes.ContainsKey(name))
            knownTypes[name] = valueType;
    }

    private static void CheckCalls(
        IReadOnlyList<Token> tokens,
        int lineNumber,
        IReadOnlyDictionary<string, string> knownTypes,
        IReadOnlyDictionary<string, FunctionType> functions,
        ICollection<string> errors)
    {
        for (var index = 0; index + 2 < tokens.Count; index++)
        {
            if (tokens[index].Type != TokenType.Keyword || tokens[index].Value != "call" ||
                tokens[index + 1].Type != TokenType.Identifier ||
                !functions.TryGetValue(tokens[index + 1].Value, out var function) ||
                tokens[index + 2].Type != TokenType.Operator || tokens[index + 2].Value != "(")
                continue;

            var close = FindMatchingDelimiter(tokens, index + 2, "(", ")");
            if (close < 0)
                continue;
            var arguments = SplitArguments(tokens, index + 3, close);
            var actualCount = arguments.Count(argument => argument.Count > 0);
            var requiredCount = function.Parameters.Count(parameter => parameter.IsRequired);
            if (actualCount < requiredCount || actualCount > function.Parameters.Count)
                errors.Add($"Line {lineNumber}: Function '{tokens[index + 1].Value}' expects {requiredCount} to {function.Parameters.Count} arguments, received {actualCount}.");

            for (var argumentIndex = 0; argumentIndex < Math.Min(actualCount, function.Parameters.Count); argumentIndex++)
            {
                var expectedType = function.Parameters[argumentIndex].TypeName;
                var actualType = InferType(arguments[argumentIndex], knownTypes, functions);
                if (expectedType is not null && actualType is not null && !AreCompatible(expectedType, actualType))
                    errors.Add($"Line {lineNumber}: Argument {argumentIndex + 1} of '{tokens[index + 1].Value}' requires {expectedType}, received {actualType}.");
            }
        }
    }

    private static string? InferType(
        IReadOnlyList<Token> tokens,
        IReadOnlyDictionary<string, string> knownTypes,
        IReadOnlyDictionary<string, FunctionType> functions)
    {
        if (tokens.Count == 0)
            return "nothing";

        if (tokens.Any(token => token.Type == TokenType.Keyword && token.Value is "and" or "or" or "not") ||
            tokens.Any(token => token.Type == TokenType.Operator && token.Value is "==" or "!=" or "<" or "<=" or ">" or ">="))
            return "boolean";
        if (tokens.Any(token => token.Type == TokenType.Operator && token.Value is "-" or "*" or "**" or "/" or "%" or "^"))
            return "number";
        if (tokens.Any(token => token.Type == TokenType.Operator && token.Value == "+"))
        {
            if (tokens.Any(token => token.Type == TokenType.String))
                return "string";
            return "number";
        }

        var first = tokens[0];
        if (first.Type == TokenType.String)
            return "string";
        if (first.Type == TokenType.Number)
            return "number";
        if (first.Type == TokenType.Keyword && first.Value is "true" or "false")
            return "boolean";
        if (first.Type == TokenType.Keyword && first.Value == "null")
            return "nothing";
        if (first.Type == TokenType.Operator && first.Value == "[")
            return "list";
        if (first.Type == TokenType.Operator && first.Value == "{")
            return "dictionary";
        if (first.Type == TokenType.Keyword && first.Value == "call" &&
            tokens.Count > 1 && tokens[1].Type == TokenType.Identifier &&
            functions.TryGetValue(tokens[1].Value, out var function))
            return function.ReturnType;
        if (first.Type == TokenType.Identifier && knownTypes.TryGetValue(first.Value, out var typeName))
        {
            if (tokens.Count > 1 && tokens[1].Type == TokenType.Operator && tokens[1].Value is "[" or ".")
                return null;
            return typeName;
        }
        if (tokens.Any(token => token.Type == TokenType.Keyword && token.Value == "call"))
            return null;
        return null;
    }

    private static bool IsKnownType(string typeName) =>
        typeName is "any" or "number" or "numeric" or "string" or "text" or "boolean" or "bool" or
            "list" or "array" or "dictionary" or "dict" or "nothing" or "null";

    private static bool IsTypeNameToken(Token token) =>
        token.Type == TokenType.Identifier || token.Type == TokenType.Keyword && token.Value == "null";

    private static int FindMatchingDelimiter(IReadOnlyList<Token> tokens, int start, string open, string close)
    {
        var depth = 0;
        for (var index = start; index < tokens.Count; index++)
        {
            if (tokens[index].Type != TokenType.Operator)
                continue;
            if (tokens[index].Value == open)
                depth++;
            else if (tokens[index].Value == close && --depth == 0)
                return index;
        }
        return -1;
    }

    private static List<List<Token>> SplitArguments(IReadOnlyList<Token> tokens, int start, int end)
    {
        var arguments = new List<List<Token>>();
        var current = new List<Token>();
        var stack = new Stack<string>();
        for (var index = start; index < end; index++)
        {
            var token = tokens[index];
            if (token.Type == TokenType.Operator)
            {
                if (token.Value is "(" or "[" or "{")
                    stack.Push(token.Value);
                else if (token.Value is ")" or "]" or "}" && stack.Count > 0)
                    stack.Pop();
                else if (token.Value == "," && stack.Count == 0)
                {
                    arguments.Add(current);
                    current = new List<Token>();
                    continue;
                }
            }
            current.Add(token);
        }
        if (current.Count > 0 || arguments.Count > 0)
            arguments.Add(current);
        return arguments;
    }

    private static bool AreCompatible(string expected, string actual)
    {
        if (expected is "any")
            return true;
        if (expected is "numeric")
            expected = "number";
        if (expected is "text")
            expected = "string";
        if (expected is "bool")
            expected = "boolean";
        if (expected is "array")
            expected = "list";
        if (expected is "dict")
            expected = "dictionary";
        if (expected is "null")
            expected = "nothing";
        return expected == actual;
    }
}
