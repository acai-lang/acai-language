using System.Text;

namespace Acai.src;

public class Lexer
{
    private readonly string _source;
    private int _position;
    private readonly List<Token> _tokens = new();
    private readonly Stack<int> _indentation = new();

    public Lexer(string source)
    {
        _source = RemoveComments(source.Replace("\r", string.Empty));
        _indentation.Push(0);
    }

    public IReadOnlyList<Token> Tokenize()
    {
        while (!IsAtEnd())
        {
            if (AtLineStart())
            {
                ReadIndentation();
                if (IsAtEnd()) break;
                if (Peek() == '\n')
                {
                    Advance();
                    continue;
                }
            }

            if (Peek() == ' ' || Peek() == '\t')
            {
                Advance();
                continue;
            }

            if (Peek() == '\n')
            {
                _tokens.Add(new Token(TokenType.NewLine, "\n"));
                Advance();
                continue;
            }

            ReadToken();
        }

        if (_tokens.Count > 0 && _tokens[^1].Type is not (TokenType.NewLine or TokenType.Indent))
            _tokens.Add(new Token(TokenType.NewLine, "\n"));
        while (_indentation.Count > 1)
        {
            _indentation.Pop();
            _tokens.Add(new Token(TokenType.Dedent, string.Empty));
        }

        return _tokens;
    }

    private static string RemoveComments(string source)
    {
        var result = new StringBuilder(source.Length);
        var inString = false;
        var escaped = false;

        for (var index = 0; index < source.Length; index++)
        {
            var current = source[index];
            if (inString)
            {
                result.Append(current);
                if (escaped)
                    escaped = false;
                else if (current == '\\')
                    escaped = true;
                else if (current == '"')
                    inString = false;
                continue;
            }

            if (current == '"')
            {
                inString = true;
                result.Append(current);
                continue;
            }

            if (current == '#')
            {
                result.Append(' ');
                while (index < source.Length && source[index] != '\n')
                    index++;
                if (index < source.Length)
                    result.Append('\n');
                continue;
            }

            if (current == '/' && index + 1 < source.Length && source[index + 1] == '*')
            {
                result.Append(' ');
                index++;
                var closed = false;
                while (++index < source.Length)
                {
                    if (source[index] == '*' && index + 1 < source.Length && source[index + 1] == '/')
                    {
                        index++;
                        closed = true;
                        break;
                    }
                    if (source[index] == '\n')
                        result.Append('\n');
                }
                if (!closed)
                    throw new InvalidOperationException("Unterminated block comment. Expected '*/'.");
                continue;
            }

            result.Append(current);
        }

        return result.ToString();
    }

    private bool AtLineStart()
    {
        if (_position == 0) return true;
        return _source[_position - 1] == '\n';
    }

    private void ReadIndentation()
    {
        var indentation = 0;
        while (!IsAtEnd() && (Peek() == ' ' || Peek() == '\t'))
        {
            indentation = Peek() == '\t' ? ((indentation / 4) + 1) * 4 : indentation + 1;
            Advance();
        }

        if (IsAtEnd() || Peek() == '\n')
            return;

        var currentIndentation = _indentation.Peek();
        if (indentation > currentIndentation)
        {
            _indentation.Push(indentation);
            _tokens.Add(new Token(TokenType.Indent, string.Empty));
            return;
        }

        if (indentation == currentIndentation)
            return;

        while (_indentation.Count > 1 && indentation < _indentation.Peek())
        {
            _indentation.Pop();
            _tokens.Add(new Token(TokenType.Dedent, string.Empty));
        }

        if (indentation != _indentation.Peek())
            throw new InvalidOperationException("Inconsistent indentation. Align this line with an existing indentation level.");
    }

    private void ReadToken()
    {
        var current = Peek();
        if ((current == 'r' || current == 'R') && PeekNext() == '"')
        {
            ReadRawString();
            return;
        }
        if (char.IsLetter(current))
        {
            ReadWord();
            return;
        }
        if (char.IsDigit(current))
        {
            ReadNumber();
            return;
        }
        if (current == '"')
        {
            ReadString();
            return;
        }
        if (IsOperatorStart(current))
        {
            ReadOperator();
            return;
        }

        Advance();
    }

    private bool IsAtEnd() => _position >= _source.Length;
    private char Peek() => IsAtEnd() ? '\0' : _source[_position];
    private char PeekNext() => _position + 1 >= _source.Length ? '\0' : _source[_position + 1];
    private char Advance() => IsAtEnd() ? '\0' : _source[_position++];

    private void ReadWord()
    {
        var start = _position;
        while (char.IsLetterOrDigit(Peek()) || Peek() == '_')
            Advance();

        var value = _source[start.._position];
        var lower = value.ToLowerInvariant();
        if (lower is "show" or "set" or "to" or "if" or "then" or "else" or "end" or "true" or "false" or "null" or "repeat" or "until" or "while" or "continue" or "stop" or "break" or "for" or "from" or "in" or "step" or "make" or "function" or "call" or "return" or "use" or "class" or "and" or "or" or "not" or "try" or "catch" or "finally" or "as")
            _tokens.Add(new Token(TokenType.Keyword, lower));
        else
            _tokens.Add(new Token(TokenType.Identifier, value));
    }

    private void ReadNumber()
    {
        var start = _position;
        while (char.IsDigit(Peek())) Advance();
        if (Peek() == '.' && char.IsDigit(PeekNext()))
        {
            Advance();
            while (char.IsDigit(Peek())) Advance();
        }
        _tokens.Add(new Token(TokenType.Number, _source[start.._position]));
    }

    private void ReadString() => ReadQuotedString(isRaw: false);

    private void ReadRawString()
    {
        Advance();
        ReadQuotedString(isRaw: true);
    }

    private void ReadQuotedString(bool isRaw)
    {
        Advance();
        var builder = new StringBuilder();
        while (!IsAtEnd() && Peek() != '"')
        {
            if (!isRaw && Peek() == '\\')
            {
                Advance();
                var escape = Peek();
                builder.Append(escape switch
                {
                    'n' => '\n',
                    't' => '\t',
                    '"' => '"',
                    '\\' => '\\',
                    _ => escape
                });
                Advance();
                continue;
            }
            if (Peek() == '\n')
                throw new InvalidOperationException("Strings cannot span multiple lines.");
            builder.Append(Advance());
        }

        if (Peek() != '"')
            throw new InvalidOperationException("Unterminated string. Expected '\"'.");
        Advance();
        _tokens.Add(new Token(TokenType.String, builder.ToString(), isRaw));
    }

    private bool IsOperatorStart(char value) => "+-*/%^=<>!(),.:[]{}".IndexOf(value) >= 0;

    private void ReadOperator()
    {
        var current = Advance();
        var op = current.ToString();
        if (((current == '=' || current == '!' || current == '<' || current == '>') && Peek() == '=') ||
            (current == '*' && Peek() == '*'))
            op += Advance();
        _tokens.Add(new Token(TokenType.Operator, op));
    }
}
