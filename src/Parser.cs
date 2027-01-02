using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Acai.src;

public class ReturnException : Exception
{
    public object? Value { get; }
    public ReturnException(object? value) { Value = value; }
}
public class ContinueException : Exception { }
public class BreakException : Exception { }

public sealed class UserFunction
{
    public string Name { get; }
    public List<FunctionParameter> Parameters { get; }
    public string? ReturnType { get; }
    public List<Token> Body { get; }
    public UserFunction(string name, IEnumerable<FunctionParameter> parameters, string? returnType, IEnumerable<Token> body)
    {
        Name = name; Parameters = parameters.ToList(); ReturnType = returnType; Body = body.ToList();
    }
}

public sealed record FunctionParameter(string Name, string? TypeName, List<Token>? DefaultTokens);

public sealed class UserClass
{
    public string Name { get; }
    public List<(string Name, List<Token>? DefaultTokens)> Parameters { get; }
    public List<Token> Body { get; }
    public UserClass(string name, IEnumerable<(string, List<Token>?)> parameters, IEnumerable<Token> body)
    {
        Name = name; Parameters = parameters.ToList(); Body = body.ToList();
    }
}

public class Parser
{
    private sealed class ExecutionBudget
    {
        private readonly int _maxSteps;
        private readonly int _maxParserDepth;
        private int _steps;
        private int _parserDepth;

        public ExecutionBudget(int maxSteps, int maxParserDepth)
        {
            if (maxSteps <= 0) throw new ArgumentOutOfRangeException(nameof(maxSteps));
            if (maxParserDepth <= 0) throw new ArgumentOutOfRangeException(nameof(maxParserDepth));
            _maxSteps = maxSteps;
            _maxParserDepth = maxParserDepth;
        }

        public void Step()
        {
            if (++_steps > _maxSteps)
                throw new InvalidOperationException($"Execution stopped after reaching the {_maxSteps} statement limit.");
        }

        public void EnterParser()
        {
            if (++_parserDepth > _maxParserDepth)
            {
                _parserDepth--;
                throw new InvalidOperationException($"Execution stopped after reaching the {_maxParserDepth} call-depth limit.");
            }
        }

        public void ExitParser() => _parserDepth--;
    }

    private readonly List<Token> _tokens;
    private int _position;

    internal readonly Dictionary<string, object> _variables;
    private readonly Dictionary<string, object>? _outerVariables;
    internal readonly Dictionary<string, UserFunction> _functions;
    internal readonly Dictionary<string, UserClass> _classes;
    private readonly Dictionary<string, string> _declaredTypes = new(StringComparer.OrdinalIgnoreCase);
    private readonly string? _basePath;
    private readonly ExecutionBudget _executionBudget;
    private readonly TextWriter _output;
    private readonly TextReader _input;

    public Parser(IReadOnlyList<Token> tokens, string? basePath = null, int maxExecutionSteps = int.MaxValue, int maxParserDepth = int.MaxValue, TextWriter? output = null, TextReader? input = null)
        : this(tokens, new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase), new Dictionary<string, UserFunction>(StringComparer.OrdinalIgnoreCase), new Dictionary<string, UserClass>(StringComparer.OrdinalIgnoreCase), null, basePath, new ExecutionBudget(maxExecutionSteps, maxParserDepth), output ?? Console.Out, input ?? Console.In)
    { }

    private Parser(IReadOnlyList<Token> tokens, string? basePath, ExecutionBudget executionBudget, TextWriter output, TextReader input)
        : this(tokens, new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase), new Dictionary<string, UserFunction>(StringComparer.OrdinalIgnoreCase), new Dictionary<string, UserClass>(StringComparer.OrdinalIgnoreCase), null, basePath, executionBudget, output, input)
    { }

    private Parser(IReadOnlyList<Token> tokens, Dictionary<string, object> variables, Dictionary<string, UserFunction> functions, Dictionary<string, UserClass> classes, Dictionary<string, object>? outerVariables, string? basePath, ExecutionBudget executionBudget, TextWriter output, TextReader input)
    {
        _tokens = tokens.Where(t => t.Type != TokenType.Unknown).ToList();
        _position = 0;
        _variables = variables;
        _outerVariables = outerVariables;
        _functions = functions;
        _classes = classes;
        _basePath = basePath;
        _executionBudget = executionBudget;
        _output = output;
        _input = input;
    }

    public void ParseAndExecute()
    {
        _executionBudget.EnterParser();
        try
        {
            while (!IsAtEnd())
            {
                if (Match(TokenType.NewLine))
                    continue;
                if (Match(TokenType.Dedent))
                    throw new InvalidOperationException("Unexpected dedent without a matching indented block.");
                ParseStatement();
            }
        }
        finally
        {
            _executionBudget.ExitParser();
        }
    }

    private void ParseStatement()
    {
        _executionBudget.Step();
        if (MatchKeyword("use")) { ParseUseStatement(); return; }
        if (MatchKeyword("show")) { var value = EvaluateExpression(); _output.WriteLine(FormatValue(value)); return; }
        if (MatchKeyword("set")) { ParseAssignment(); return; }
        if (MatchKeyword("if")) { ParseIfStatement(); return; }
        if (MatchKeyword("repeat")) { ParseRepeatStatement(); return; }
        if (MatchKeyword("for")) { ParseForStatement(); return; }
        if (MatchKeyword("try")) { ParseTryStatement(); return; }
        if (MatchKeyword("make")) { ParseMakeDefinition(); return; }
        if (MatchKeyword("call")) { EvaluateCallExpression(); return; }
        if (MatchKeyword("continue")) throw new ContinueException();
        if (MatchKeyword("stop") || MatchKeyword("break")) throw new BreakException();
        if (MatchKeyword("return")) { var value = EvaluateExpression(); throw new ReturnException(value); }

        throw new InvalidOperationException($"Unexpected statement starting with '{CurrentToken().Value}'.");
    }

    private void ParseUseStatement()
    {
        string path;
        if (Match(TokenType.String)) path = PreviousToken().Value;
        else path = Consume(TokenType.Identifier, "Expected file name after 'use'.").Value;
        if (!path.EndsWith(".acai", StringComparison.OrdinalIgnoreCase)) path += ".acai";
        var baseDir = _basePath ?? Directory.GetCurrentDirectory();
        var full = Path.IsPathRooted(path) ? path : Path.Combine(baseDir, path);
        if (!File.Exists(full)) { _output.WriteLine($"Error: Imported file '{full}' not found."); return; }
        var source = File.ReadAllText(full);
        var lexer = new Lexer(source);
        var tokens = lexer.Tokenize();
        var imported = new Parser(tokens, Path.GetDirectoryName(full), _executionBudget, _output, _input);
        // share same dictionaries so definitions persist
        imported._functions.Clear(); foreach (var kvp in _functions) imported._functions[kvp.Key] = kvp.Value;
        imported._classes.Clear(); foreach (var kvp in _classes) imported._classes[kvp.Key] = kvp.Value;
        imported._variables.Clear(); foreach (var kvp in _variables) imported._variables[kvp.Key] = kvp.Value;
        imported.ParseAndExecute();
        foreach (var kvp in imported._functions) _functions[kvp.Key] = kvp.Value;
        foreach (var kvp in imported._classes) _classes[kvp.Key] = kvp.Value;
        foreach (var kvp in imported._variables) _variables[kvp.Key] = kvp.Value;
    }

    private void ParseAssignment()
    {
        var nameToken = Consume(TokenType.Identifier, "Expected variable name after 'set'.");
        var variableName = nameToken.Value;

        if (CheckOperator("[") || CheckOperator("."))
        {
            object? container;
            if (!TryGetVariable(variableName, out container))
            {
                if (CheckOperator("."))
                {
                    container = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    AssignVariable(variableName, container);
                }
                else
                    throw new InvalidOperationException($"Collection '{variableName}' is not defined.");
            }

            object? key;
            while (true)
            {
                var isIndex = MatchOperator("[");
                if (isIndex)
                {
                    key = EvaluateExpression();
                    ConsumeOperator("]", "Expected ']' after collection index.");
                }
                else
                {
                    ConsumeOperator(".", "Expected a collection index or property.");
                    key = Consume(TokenType.Identifier, "Expected property name after '.'.").Value;
                }

                if (!CheckOperator("[") && !CheckOperator("."))
                    break;
                container = GetCollectionItem(container, key);
            }

            if (!MatchKeyword("to") && !MatchOperator("="))
                throw new InvalidOperationException("Expected 'to' or '=' after collection target.");
            SetCollectionItem(container, key, EvaluateExpression());
            return;
        }

        string? declaredType = null;
        if (MatchOperator(":"))
            declaredType = ConsumeTypeName("Expected type name after ':'.");
        if (MatchKeyword("to") || MatchOperator("="))
        {
            var value = EvaluateExpression();
            if (declaredType is not null)
            {
                ValidateType(variableName, declaredType, value);
                _declaredTypes[variableName] = declaredType;
            }
            else if (_declaredTypes.TryGetValue(variableName, out var existingType))
            {
                ValidateType(variableName, existingType, value);
            }
            AssignVariable(variableName, value);
            return;
        }
        throw new InvalidOperationException("Expected 'to' or '=' after variable name in assignment.");
    }

    private void ParseIfStatement()
    {
        var conditionStart = _position;
        _ = EvaluateExpression();
        var conditionTokens = _tokens.GetRange(conditionStart, _position - conditionStart);
        var trueBranch = CollectIndentedBlockTokens();
        var falseBranch = new List<Token>();
        if (MatchKeyword("else"))
        {
            if (MatchKeyword("if"))
                falseBranch = CollectIfChainTokens();
            else
                falseBranch = CollectIndentedBlockTokens();
        }

        var conditionValue = EvaluateExpressionFromTokens(conditionTokens);
        if (IsTrue(conditionValue))
        {
            var trueParser = CreateChildParser(trueBranch);
            trueParser.ParseAndExecute();
            CopyVariablesFromChild(trueParser);
        }
        else if (falseBranch.Count > 0)
        {
            var falseParser = CreateChildParser(falseBranch);
            falseParser.ParseAndExecute();
            CopyVariablesFromChild(falseParser);
        }
    }

    private void ParseRepeatStatement()
    {
        var isWhile = MatchKeyword("while");
        var isUntil = false;
        if (!isWhile) isUntil = MatchKeyword("until");
        if (!isWhile && !isUntil) throw new InvalidOperationException("Expected 'while' or 'until' after 'repeat'.");

        var conditionStart = _position;
        _ = EvaluateExpression();
        var conditionTokens = _tokens.GetRange(conditionStart, _position - conditionStart);
        var bodyTokens = CollectIndentedBlockTokens();

        while (true)
        {
            _executionBudget.Step();
            object? conditionValue = EvaluateExpressionFromTokens(conditionTokens);
            if (isWhile && !IsTrue(conditionValue)) break;
            if (isUntil && IsTrue(conditionValue)) break;

            var bodyParser = CreateChildParser(bodyTokens);
            try { bodyParser.ParseAndExecute(); }
            catch (ContinueException) { CopyVariablesFromChild(bodyParser); continue; }
            catch (BreakException) { CopyVariablesFromChild(bodyParser); break; }
            catch (ReturnException) { CopyVariablesFromChild(bodyParser); throw; }
            CopyVariablesFromChild(bodyParser);
        }
    }

    private void ParseForStatement()
    {
        var nameToken = Consume(TokenType.Identifier, "Expected loop variable name after 'for'.");
        var variableName = nameToken.Value;
        if (MatchKeyword("in"))
        {
            var collection = EvaluateExpression();
            var foreachBodyTokens = CollectIndentedBlockTokens();
            foreach (var item in EnumerateCollection(collection))
            {
                AssignVariable(variableName, item);
                var bodyParser = CreateChildParser(foreachBodyTokens);
                try { bodyParser.ParseAndExecute(); }
                catch (ContinueException) { CopyVariablesFromChild(bodyParser); continue; }
                catch (BreakException) { CopyVariablesFromChild(bodyParser); break; }
                catch (ReturnException) { CopyVariablesFromChild(bodyParser); throw; }
                CopyVariablesFromChild(bodyParser);
            }
            return;
        }
        ConsumeKeyword("from", "Expected 'from' after loop variable.");

        var startStart = _position; _ = EvaluateExpression(); var startTokens = _tokens.GetRange(startStart, _position - startStart);
        ConsumeKeyword("to", "Expected 'to' after loop start value."); var endStart = _position; _ = EvaluateExpression(); var endTokens = _tokens.GetRange(endStart, _position - endStart);

        List<Token>? stepTokens = null;
        if (MatchKeyword("step")) { var stepStart = _position; _ = EvaluateExpression(); stepTokens = _tokens.GetRange(stepStart, _position - stepStart); }

        var bodyTokens = CollectIndentedBlockTokens();

        var startValue = ToNumber(EvaluateExpressionFromTokens(startTokens));
        var endValue = ToNumber(EvaluateExpressionFromTokens(endTokens));
        var stepValue = stepTokens is null ? 1 : ToNumber(EvaluateExpressionFromTokens(stepTokens)); if (stepValue == 0) stepValue = 1;

        var current = startValue;
        while (true)
        {
            if (stepValue > 0 && current > endValue) break;
            if (stepValue < 0 && current < endValue) break;
            _executionBudget.Step();
            AssignVariable(variableName, current);
            var bodyParser = CreateChildParser(bodyTokens);
            try { bodyParser.ParseAndExecute(); }
            catch (ContinueException) { CopyVariablesFromChild(bodyParser); current += stepValue; continue; }
            catch (BreakException) { CopyVariablesFromChild(bodyParser); break; }
            catch (ReturnException) { CopyVariablesFromChild(bodyParser); throw; }
            CopyVariablesFromChild(bodyParser);
            current += stepValue;
        }
    }

    private void ParseTryStatement()
    {
        var tryBody = CollectIndentedBlockTokens();
        List<Token>? catchBody = null;
        string? catchName = null;
        List<Token>? finallyBody = null;

        if (MatchKeyword("catch"))
        {
            if (Check(TokenType.Identifier))
                catchName = Advance().Value;
            catchBody = CollectIndentedBlockTokens();
        }
        if (MatchKeyword("finally"))
            finallyBody = CollectIndentedBlockTokens();
        if (catchBody is null && finallyBody is null)
            throw new InvalidOperationException("'try' must be followed by 'catch' or 'finally'.");

        Exception? pending = null;
        try
        {
            var bodyParser = CreateChildParser(tryBody);
            bodyParser.ParseAndExecute();
            CopyVariablesFromChild(bodyParser);
        }
        catch (Exception ex) when (ex is not ReturnException and not BreakException and not ContinueException)
        {
            if (catchBody is null)
                pending = ex;
            else
            {
                var handler = CreateChildParser(catchBody);
                if (catchName is not null)
                    handler._variables[catchName] = ex.Message;
                handler.ParseAndExecute();
                CopyVariablesFromChild(handler);
            }
        }
        finally
        {
            if (finallyBody is not null)
            {
                var finalizer = CreateChildParser(finallyBody);
                finalizer.ParseAndExecute();
                CopyVariablesFromChild(finalizer);
            }
        }
        if (pending is not null)
            throw pending;
    }

    private void ParseMakeDefinition()
    {
        if (CheckKeyword("function")) { ConsumeKeyword("function", "Expected 'function' after 'make'."); ParseFunctionDefInner(); return; }
        if (CheckKeyword("class")) { ConsumeKeyword("class", "Expected 'class' after 'make'."); ParseClassDefInner(); return; }
        throw new InvalidOperationException("Expected 'function' or 'class' after 'make'.");
    }

    private void ParseFunctionDefInner()
    {
        var nameToken = Consume(TokenType.Identifier, "Expected function name."); var functionName = nameToken.Value;
        var parameters = new List<FunctionParameter>();
        ConsumeOperator("(", "Expected '(' before function parameters.");
        while (!MatchOperator(")"))
        {
            if (MatchOperator(",")) continue;
            var parameterName = Consume(TokenType.Identifier, "Expected parameter name inside '()'.").Value;
            string? parameterType = null;
            if (MatchOperator(":"))
                parameterType = ConsumeTypeName("Expected parameter type after ':'.");
            List<Token>? defaultTokens = null;
            if (MatchOperator("="))
            {
                var defaultStart = _position;
                var nesting = 0;
                while (!IsAtEnd())
                {
                    if (CheckOperator("(") || CheckOperator("[") || CheckOperator("{")) nesting++;
                    else if (CheckOperator(")") && nesting == 0) break;
                    else if (CheckOperator(")") || CheckOperator("]") || CheckOperator("}")) nesting--;
                    if (nesting == 0 && CheckOperator(",")) break;
                    Advance();
                }
                defaultTokens = _tokens.GetRange(defaultStart, _position - defaultStart);
            }
            if (defaultTokens is null && parameters.Any(parameter => parameter.DefaultTokens is not null))
                throw new InvalidOperationException($"Required parameter '{parameterName}' cannot follow a parameter with a default value.");
            parameters.Add(new FunctionParameter(parameterName, parameterType, defaultTokens));
        }
        string? returnType = null;
        if (MatchOperator(":"))
            returnType = ConsumeTypeName("Expected return type after ':'.");
        var bodyTokens = CollectIndentedBlockTokens();
        _functions[functionName] = new UserFunction(functionName, parameters, returnType, bodyTokens);
    }

    private void ParseClassDefInner()
    {
        var nameToken = Consume(TokenType.Identifier, "Expected class name."); var className = nameToken.Value;
        var parameters = new List<(string, List<Token>?)>();
        if (MatchOperator("("))
        {
            while (!MatchOperator(")"))
            {
                if (MatchOperator(",")) continue;
                var paramName = Consume(TokenType.Identifier, "Expected parameter name inside '()'.").Value;
                List<Token>? defaultTokens = null;
                if (MatchOperator("="))
                {
                    var exprStart = _position;
                    while (!IsAtEnd() && !CheckOperator(",") && !CheckOperator(")")) Advance();
                    defaultTokens = _tokens.GetRange(exprStart, _position - exprStart);
                }
                parameters.Add((paramName, defaultTokens));
            }
        }
        var bodyTokens = CollectIndentedBlockTokens();
        _classes[className] = new UserClass(className, parameters, bodyTokens);
    }

    private object? EvaluateCallExpression()
    {
        var nameToken = Consume(TokenType.Identifier, "Expected function name after 'call'.");
        var functionName = nameToken.Value;
        var args = new List<object?>();
        if (MatchOperator("(")) { while (!MatchOperator(")")) { if (MatchOperator(",")) { continue; } args.Add(EvaluateExpression()); } }
        else
        {
            if (_functions.TryGetValue(functionName, out var function)) { foreach (var _ in function.Parameters) args.Add(EvaluateExpression()); }
            else if (_classes.ContainsKey(functionName)) { var cls = _classes[functionName]; foreach (var _ in cls.Parameters) args.Add(EvaluateExpression()); }
            else { if (!IsAtEnd() && (Check(TokenType.String) || Check(TokenType.Number) || Check(TokenType.Identifier) || CheckOperator("("))) { args.Add(EvaluateExpression()); } }
        }

        if (string.Equals(functionName, "append", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Count != 2 || args[0] is not List<object?> target)
                throw new InvalidOperationException("append expects a list and a value.");
            target.Add(args[1]);
            return target;
        }
        if (string.Equals(functionName, "length", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Count != 1)
                throw new InvalidOperationException("length expects one list, dictionary, or string.");
            return args[0] switch
            {
                List<object?> list => (double)list.Count,
                Dictionary<string, object?> dictionary => (double)dictionary.Count,
                string text => (double)text.Length,
                _ => throw new InvalidOperationException("length expects a list, dictionary, or string.")
            };
        }
        if (string.Equals(functionName, "input", StringComparison.OrdinalIgnoreCase)) { var prompt = args.Count > 0 ? args[0]?.ToString() ?? string.Empty : string.Empty; if (!string.IsNullOrEmpty(prompt)) _output.Write(prompt); var line = _input.ReadLine(); return line ?? string.Empty; }

        if (_classes.TryGetValue(functionName, out var classDef))
        {
            if (args.Count > classDef.Parameters.Count)
                throw new InvalidOperationException($"Class '{functionName}' accepts at most {classDef.Parameters.Count} arguments.");
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < classDef.Parameters.Count; i++)
            {
                var (pname, defaultTokens) = classDef.Parameters[i];
                if (i < args.Count) values[pname] = args[i];
                else if (defaultTokens != null) values[pname] = EvaluateExpressionFromTokens(defaultTokens);
                else throw new InvalidOperationException($"Missing required parameter '{pname}' for class '{functionName}'.");
            }
            var instance = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in values) instance[kvp.Key] = kvp.Value;
            var bodyParser = CreateChildParser(classDef.Body);
            foreach (var kvp in values)
                bodyParser._variables[kvp.Key] = kvp.Value!;
            bodyParser._variables["self"] = instance;
            try { bodyParser.ParseAndExecute(); }
            catch (ReturnException) { }
            CopyVariablesFromChild(bodyParser);
            return instance;
        }

        if (!_functions.TryGetValue(functionName, out var userFunction)) throw new InvalidOperationException($"Function '{functionName}' is not defined.");
        return ExecuteFunction(userFunction, args);
    }

    private object? ExecuteFunction(UserFunction function, List<object?> arguments)
    {
        if (arguments.Count > function.Parameters.Count)
            throw new InvalidOperationException($"Function '{function.Name}' accepts at most {function.Parameters.Count} arguments.");
        var localVars = new Dictionary<string, object>(_variables, StringComparer.OrdinalIgnoreCase);
        var localParser = new Parser(Array.Empty<Token>(), _basePath, _executionBudget, _output, _input);
        localParser._functions.Clear(); foreach (var kvp in _functions) localParser._functions[kvp.Key] = kvp.Value;
        localParser._classes.Clear(); foreach (var kvp in _classes) localParser._classes[kvp.Key] = kvp.Value;
        localParser._variables.Clear(); foreach (var kvp in _variables) localParser._variables[kvp.Key] = kvp.Value;
        for (var i = 0; i < function.Parameters.Count; i++)
        {
            var parameter = function.Parameters[i];
            object? value;
            if (i < arguments.Count)
                value = arguments[i];
            else if (parameter.DefaultTokens is not null)
                value = localParser.EvaluateExpressionFromTokens(parameter.DefaultTokens);
            else
                throw new InvalidOperationException($"Function '{function.Name}' is missing required parameter '{parameter.Name}'.");

            if (parameter.TypeName is not null)
                ValidateType(parameter.Name, parameter.TypeName, value);
            localVars[parameter.Name] = value!;
            localParser._variables[parameter.Name] = value!;
        }
        var childParser = new Parser(function.Body, _basePath, _executionBudget, _output, _input);
        // share functions and classes
        childParser._functions.Clear(); foreach (var kvp in _functions) childParser._functions[kvp.Key] = kvp.Value;
        childParser._classes.Clear(); foreach (var kvp in _classes) childParser._classes[kvp.Key] = kvp.Value;
        childParser._variables.Clear(); foreach (var kvp in localVars) childParser._variables[kvp.Key] = kvp.Value;
        foreach (var declaredType in _declaredTypes)
            childParser._declaredTypes[declaredType.Key] = declaredType.Value;
        foreach (var parameter in function.Parameters)
            if (parameter.TypeName is not null)
                childParser._declaredTypes[parameter.Name] = parameter.TypeName;
        try { childParser.ParseAndExecute(); }
        catch (ReturnException re)
        {
            if (function.ReturnType is not null)
                ValidateType($"return value of '{function.Name}'", function.ReturnType, re.Value);
            return re.Value;
        }
        if (function.ReturnType is not null)
            ValidateType($"return value of '{function.Name}'", function.ReturnType, null);
        return null;
    }

    private object? EvaluateExpressionFromTokens(IReadOnlyList<Token> tokens)
    {
        var parser = new Parser(tokens, _basePath, _executionBudget, _output, _input);
        parser._functions.Clear(); foreach (var kvp in _functions) parser._functions[kvp.Key] = kvp.Value;
        parser._classes.Clear(); foreach (var kvp in _classes) parser._classes[kvp.Key] = kvp.Value;
        parser._variables.Clear(); foreach (var kvp in _variables) parser._variables[kvp.Key] = kvp.Value;
        return parser.EvaluateExpression();
    }

    private List<Token> CollectIndentedBlockTokens()
    {
        Consume(TokenType.NewLine, "Expected a newline before the indented block.");
        return CollectIndentedBodyTokens();
    }

    private List<Token> CollectIndentedBodyTokens()
    {
        while (Match(TokenType.NewLine)) { }
        Consume(TokenType.Indent, "Expected an indented block.");
        return CollectIndentedTokensAfterIndent();
    }

    private List<Token> CollectIndentedTokensAfterIndent()
    {
        var tokens = new List<Token>();
        var depth = 1;
        while (!IsAtEnd() && depth > 0)
        {
            var token = Advance();
            if (token.Type == TokenType.Indent)
                depth++;
            else if (token.Type == TokenType.Dedent)
                depth--;

            if (depth > 0)
                tokens.Add(token);
        }
        if (depth != 0)
            throw new InvalidOperationException("Unterminated indented block.");
        return tokens;
    }

    private List<Token> CollectIfChainTokens()
    {
        var tokens = new List<Token> { PreviousToken() };
        while (!IsAtEnd() && !Check(TokenType.NewLine))
            tokens.Add(Advance());
        tokens.Add(Consume(TokenType.NewLine, "Expected a newline after the else-if condition."));
        while (Check(TokenType.NewLine))
            tokens.Add(Advance());
        tokens.Add(Consume(TokenType.Indent, "Expected an indented else-if block."));
        tokens.AddRange(CollectIndentedTokensAfterIndent());
        tokens.Add(new Token(TokenType.Dedent, string.Empty));

        if (MatchKeyword("else"))
        {
            tokens.Add(PreviousToken());
            if (MatchKeyword("if"))
                tokens.AddRange(CollectIfChainTokens());
            else
            {
                tokens.Add(Consume(TokenType.NewLine, "Expected a newline after 'else'."));
                while (Check(TokenType.NewLine))
                    tokens.Add(Advance());
                tokens.Add(Consume(TokenType.Indent, "Expected an indented else block."));
                tokens.AddRange(CollectIndentedTokensAfterIndent());
                tokens.Add(new Token(TokenType.Dedent, string.Empty));
            }
        }
        return tokens;
    }

    private object? EvaluateExpression() => ParseOr();

    private object? ParseOr()
    {
        var left = ParseAnd();
        while (MatchKeyword("or"))
        {
            var right = ParseAnd();
            left = IsTruthy(left) || IsTruthy(right);
        }
        return left;
    }

    private object? ParseAnd()
    {
        var left = ParseNot();
        while (MatchKeyword("and"))
        {
            var right = ParseNot();
            left = IsTruthy(left) && IsTruthy(right);
        }
        return left;
    }

    private object? ParseNot()
    {
        if (MatchKeyword("not"))
            return !IsTruthy(ParseNot());
        return ParseEquality();
    }

    private object? ParseEquality()
    {
        var left = ParseComparison();
        while (MatchOperator("==") || MatchOperator("!=")) { var op = PreviousToken().Value; var right = ParseComparison(); left = EvaluateComparison(left, right, op); }
        return left;
    }

    private object? ParseComparison()
    {
        var left = ParseTerm();
        while (MatchOperator("<") || MatchOperator("<=") || MatchOperator(">") || MatchOperator(">=")) { var op = PreviousToken().Value; var right = ParseTerm(); left = EvaluateComparison(left, right, op); }
        return left;
    }

    private object? ParseTerm()
    {
        var left = ParseFactor();
        while (MatchOperator("+") || MatchOperator("-")) { var op = PreviousToken().Value; var right = ParseFactor(); left = EvaluateArithmetic(left, right, op); }
        return left;
    }

    private object? ParseFactor()
    {
        var left = ParseUnary();
        while (MatchOperator("*") || MatchOperator("/") || MatchOperator("%")) { var op = PreviousToken().Value; var right = ParseUnary(); left = EvaluateArithmetic(left, right, op); }
        return left;
    }

    private object? ParseUnary()
    {
        if (MatchOperator("-")) { var right = ParseUnary(); return NegateValue(right); }
        return ParsePower();
    }

    private object? ParsePower()
    {
        var left = ParsePrimary();
        if (MatchOperator("^") || MatchOperator("**"))
            return EvaluateArithmetic(left, ParseUnary(), "^");
        return left;
    }

    private object? ParsePostfix(object? value)
    {
        while (true)
        {
            if (MatchOperator("["))
            {
                var key = EvaluateExpression();
                ConsumeOperator("]", "Expected ']' after collection index.");
                value = GetCollectionItem(value, key);
                continue;
            }
            if (MatchOperator("."))
            {
                var property = Consume(TokenType.Identifier, "Expected property name after '.'.").Value;
                value = GetCollectionItem(value, property);
                continue;
            }
            break;
        }
        return value;
    }

    private object? ParsePrimary() => ParsePostfix(ParseAtom());

    private object? ParseAtom()
    {
        if (Match(TokenType.Number)) { var token = PreviousToken(); return double.Parse(token.Value, CultureInfo.InvariantCulture); }
        if (Match(TokenType.String)) { var token = PreviousToken(); return token.IsRaw ? token.Value : EvaluateInterpolatedString(token.Value); }
        if (MatchKeyword("true")) return true;
        if (MatchKeyword("false")) return false;
        if (MatchKeyword("null")) return null;
        if (MatchKeyword("call")) return EvaluateCallExpression();
        if (MatchOperator("["))
        {
            var list = new List<object?>();
            while (!MatchOperator("]"))
            {
                if (MatchOperator(",")) continue;
                list.Add(EvaluateExpression());
                if (CheckOperator(","))
                    Advance();
                else if (!CheckOperator("]"))
                    throw new InvalidOperationException("Expected ',' or ']' after list item.");
            }
            return list;
        }
        if (MatchOperator("{"))
        {
            var dictionary = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            while (!MatchOperator("}"))
            {
                if (MatchOperator(",")) continue;
                var key = ParsePrimary()?.ToString() ?? string.Empty;
                ConsumeOperator(":", "Expected ':' after dictionary key.");
                dictionary[key] = EvaluateExpression();
                if (CheckOperator(","))
                    Advance();
                else if (!CheckOperator("}"))
                    throw new InvalidOperationException("Expected ',' or '}' after dictionary entry.");
            }
            return dictionary;
        }
        if (Match(TokenType.Identifier))
        {
            var name = PreviousToken().Value;
            if (TryGetVariable(name, out var value))
                return value;
            throw new InvalidOperationException($"Variable '{name}' is not defined.");
        }
        if (MatchOperator("(")) { var expression = EvaluateExpression(); ConsumeOperator(")", "Expected ')' after expression."); return expression; }
        throw new InvalidOperationException($"Unable to parse expression at '{CurrentToken().Value}'.");
    }

    private object? EvaluateInterpolatedString(string template)
    {
        var builder = new StringBuilder();
        var index = 0;
        while (index < template.Length)
        {
            if (template[index] == '{')
            {
                var endIndex = template.IndexOf('}', index + 1);
                if (endIndex == -1) { builder.Append(template[index]); index++; continue; }
                var expressionText = template[(index + 1)..endIndex];
                var expressionTokens = new Lexer(expressionText).Tokenize();
                var expressionValue = EvaluateExpressionFromTokens(expressionTokens);
                builder.Append(FormatValue(expressionValue));
                index = endIndex + 1; continue;
            }
            builder.Append(template[index]); index++;
        }
        return builder.ToString();
    }

    private object? EvaluateArithmetic(object? left, object? right, string op)
    {
        if (op == "+")
        {
            if (left is string or null || right is string or null) return (left?.ToString() ?? string.Empty) + (right?.ToString() ?? string.Empty);
            return ToNumber(left) + ToNumber(right);
        }
        var leftNumber = ToNumber(left); var rightNumber = ToNumber(right);
        return op switch
        {
            "-" => leftNumber - rightNumber,
            "*" => leftNumber * rightNumber,
            "/" => rightNumber == 0 ? throw new DivideByZeroException("Division by zero.") : leftNumber / rightNumber,
            "%" => rightNumber == 0 ? throw new DivideByZeroException("Modulo by zero.") : leftNumber % rightNumber,
            "^" => Math.Pow(leftNumber, rightNumber),
            _ => throw new InvalidOperationException($"Unsupported arithmetic operator '{op}'.")
        };
    }

    private object EvaluateComparison(object? left, object? right, string op)
    {
        if (left is string || right is string)
        {
            var leftString = left?.ToString() ?? string.Empty; var rightString = right?.ToString() ?? string.Empty;
            return op switch { "==" => leftString == rightString, "!=" => leftString != rightString, _ => throw new InvalidOperationException($"Operator '{op}' is not supported for string comparison.") };
        }
        if (left is bool || right is bool || left is null || right is null)
            return op switch
            {
                "==" => Equals(left, right),
                "!=" => !Equals(left, right),
                _ => throw new InvalidOperationException($"Operator '{op}' requires numbers or strings.")
            };
        var leftNumber = ToNumber(left); var rightNumber = ToNumber(right);
        return op switch { "==" => leftNumber == rightNumber, "!=" => leftNumber != rightNumber, "<" => leftNumber < rightNumber, "<=" => leftNumber <= rightNumber, ">" => leftNumber > rightNumber, ">=" => leftNumber >= rightNumber, _ => throw new InvalidOperationException($"Unsupported comparison operator '{op}'.") };
    }

    private static bool IsTruthy(object? value) => IsTrue(value);

    private static IEnumerable<object?> EnumerateCollection(object? value) => value switch
    {
        List<object?> list => list.ToArray(),
        Dictionary<string, object?> dictionary => dictionary.Keys.Cast<object?>().ToArray(),
        string text => text.Select(character => (object?)character.ToString()),
        _ => throw new InvalidOperationException("A for-each loop requires a list, dictionary, or string.")
    };

    private static object? GetCollectionItem(object? collection, object? key)
    {
        if (collection is List<object?> list)
        {
            var index = ToIndex(key);
            if (index < 0 || index >= list.Count)
                throw new IndexOutOfRangeException($"List index {index} is outside the list.");
            return list[index];
        }
        if (collection is Dictionary<string, object?> dictionary)
        {
            var name = key?.ToString() ?? string.Empty;
            if (!dictionary.TryGetValue(name, out var value))
                throw new KeyNotFoundException($"Dictionary key '{name}' was not found.");
            return value;
        }
        if (collection is string text)
        {
            var index = ToIndex(key);
            if (index < 0 || index >= text.Length)
                throw new IndexOutOfRangeException($"String index {index} is outside the string.");
            return text[index].ToString();
        }
        throw new InvalidOperationException("Only lists, dictionaries, and strings can be indexed.");
    }

    private static void SetCollectionItem(object? collection, object? key, object? value)
    {
        if (collection is List<object?> list)
        {
            var index = ToIndex(key);
            if (index < 0 || index >= list.Count)
                throw new IndexOutOfRangeException($"List index {index} is outside the list.");
            list[index] = value;
            return;
        }
        if (collection is Dictionary<string, object?> dictionary)
        {
            dictionary[key?.ToString() ?? string.Empty] = value;
            return;
        }
        throw new InvalidOperationException("Only lists and dictionaries can be updated by index.");
    }

    private static void ValidateType(string name, string typeName, object? value)
    {
        var matches = typeName.ToLowerInvariant() switch
        {
            "any" => true,
            "number" or "numeric" => value is double or int or long or float or decimal,
            "string" or "text" => value is string,
            "boolean" or "bool" => value is bool,
            "list" or "array" => value is List<object?>,
            "dictionary" or "dict" => value is Dictionary<string, object?>,
            "nothing" or "null" => value is null,
            _ => throw new InvalidOperationException($"Unknown type '{typeName}' in declaration for '{name}'.")
        };
        if (!matches)
            throw new InvalidOperationException($"Type error: '{name}' requires {typeName}, but received {GetTypeName(value)}.");
    }

    private static string GetTypeName(object? value) => value switch
    {
        null => "nothing",
        bool => "boolean",
        string => "string",
        List<object?> => "list",
        Dictionary<string, object?> => "dictionary",
        double or int or long or float or decimal => "number",
        _ => value.GetType().Name
    };

    private static double ToNumber(object? value) => value switch
    {
        double d => d,
        int i => i,
        long l => l,
        float f => f,
        decimal m => (double)m,
        string s when double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) => parsed,
        _ => throw new InvalidOperationException($"Expected a number, received {GetTypeName(value)}.")
    };

    private static int ToIndex(object? value)
    {
        var number = ToNumber(value);
        if (!double.IsFinite(number) || number != Math.Truncate(number) || number < int.MinValue || number > int.MaxValue)
            throw new InvalidOperationException("Collection indexes must be whole numbers within the supported range.");
        return (int)number;
    }

    private static object NegateValue(object? value) => -ToNumber(value);

    private static string FormatValue(object? value) => value switch
    {
        null => string.Empty,
        List<object?> list => $"[{string.Join(", ", list.Select(FormatValue))}]",
        Dictionary<string, object?> dictionary => $"{{{string.Join(", ", dictionary.Select(entry => $"{entry.Key}: {FormatValue(entry.Value)}"))}}}",
        bool boolean => boolean ? "true" : "false",
        double number => number.ToString("G", CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };
    private static bool IsTrue(object? value) => value switch { null => false, bool b => b, string s => !string.IsNullOrEmpty(s), double d => Math.Abs(d) > double.Epsilon, int i => i != 0, _ => true };

    private Token Consume(TokenType type, string message) { if (Check(type)) return Advance(); throw new InvalidOperationException(message); }
    private string ConsumeTypeName(string message)
    {
        if (Check(TokenType.Identifier) || CheckKeyword("null"))
            return Advance().Value;
        throw new InvalidOperationException(message);
    }
    private void ConsumeKeyword(string keyword, string message) { if (!MatchKeyword(keyword)) throw new InvalidOperationException(message); }
    private void ConsumeOperator(string op, string message) { if (!MatchOperator(op)) throw new InvalidOperationException(message); }

    private bool Match(TokenType type) { if (Check(type)) { Advance(); return true; } return false; }
    private bool MatchKeyword(string keyword) { if (Check(TokenType.Keyword) && CurrentToken().Value.Equals(keyword, StringComparison.OrdinalIgnoreCase)) { Advance(); return true; } return false; }
    private bool MatchOperator(string op) { if (Check(TokenType.Operator) && CurrentToken().Value == op) { Advance(); return true; } return false; }
    private bool Check(TokenType type) { if (IsAtEnd()) return false; return CurrentToken().Type == type; }
    private bool CheckKeyword(string keyword) { if (IsAtEnd()) return false; return CurrentToken().Type == TokenType.Keyword && CurrentToken().Value.Equals(keyword, StringComparison.OrdinalIgnoreCase); }
    private bool CheckOperator(string op) { if (IsAtEnd()) return false; return CurrentToken().Type == TokenType.Operator && CurrentToken().Value == op; }

    private Token Advance() { if (!IsAtEnd()) _position++; return PreviousToken(); }

    private bool CheckNextKeyword(string keyword)
    {
        var idx = _position + 1;
        if (idx >= _tokens.Count) return false;
        return _tokens[idx].Type == TokenType.Keyword && _tokens[idx].Value.Equals(keyword, StringComparison.OrdinalIgnoreCase);
    }
    private bool IsAtEnd() => _position >= _tokens.Count;
    private Token CurrentToken() => IsAtEnd() ? new Token(TokenType.Unknown, "<end>") : _tokens[_position];
    private Token PreviousToken() => _position <= 0 ? new Token(TokenType.Unknown, "<start>") : _tokens[_position - 1];

    private bool TryGetVariable(string name, out object? value) { if (_variables.TryGetValue(name, out value)) return true; if (_outerVariables != null && _outerVariables.TryGetValue(name, out value)) return true; value = null; return false; }
    private void AssignVariable(string name, object? value) { if (_variables.ContainsKey(name) || _outerVariables == null || !_outerVariables.ContainsKey(name)) { _variables[name] = value!; return; } _outerVariables[name] = value!; }

    private Parser CreateChildParser(List<Token> tokens)
    {
        var childVariables = new Dictionary<string, object>(_variables, StringComparer.OrdinalIgnoreCase);
        var childFunctions = _functions;
        var childClasses = _classes;
        var child = new Parser(tokens, childVariables, childFunctions, childClasses, _outerVariables ?? _variables, _basePath, _executionBudget, _output, _input);
        foreach (var declaredType in _declaredTypes)
            child._declaredTypes[declaredType.Key] = declaredType.Value;
        return child;
    }

    private void CopyVariablesFromChild(Parser child)
    {
        foreach (var kvp in child._variables)
            _variables[kvp.Key] = kvp.Value;
        foreach (var declaredType in child._declaredTypes)
            _declaredTypes[declaredType.Key] = declaredType.Value;
    }
}
