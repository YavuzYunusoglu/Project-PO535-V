using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DialogueSystem.Expressions
{
    public enum TokenType
    {
        Number,
        String,
        Identifier,
        Operator,
        LeftParen,
        RightParen,
        End
    }

    public readonly struct Token
    {
        public readonly TokenType type;
        public readonly string text;
        public readonly double number;
        public readonly int position;

        public Token(TokenType _type, string _text, int _position, double _number = 0)
        {
            type = _type;
            text = _text;
            position = _position;
            number = _number;
        }

        public override string ToString() => type == TokenType.End ? "end of expression" : $"'{text}'";
    }

    public class ExpressionException : Exception
    {
        public ExpressionException(string message) : base(message) { }
    }

    // Splits an expression string into tokens.
    public static class ExpressionTokenizer
    {
        // Longest operators first so "==" wins over "=".
        private static readonly string[] operators =
        {
            "===", "!==", "==", "!=", "<=", ">=", "&&", "||",
            "<", ">", "!", "+", "-", "*", "/", "%", "="
        };

        public static List<Token> Tokenize(string source)
        {
            var tokens = new List<Token>();
            var i = 0;
            while (i < source.Length)
            {
                var c = source[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }

                if (c == '(') { tokens.Add(new Token(TokenType.LeftParen, "(", i)); i++; continue; }
                if (c == ')') { tokens.Add(new Token(TokenType.RightParen, ")", i)); i++; continue; }

                if (c == '"' || c == '\'')
                {
                    tokens.Add(ReadString(source, ref i));
                    continue;
                }

                if (char.IsDigit(c) || (c == '.' && i + 1 < source.Length && char.IsDigit(source[i + 1])))
                {
                    tokens.Add(ReadNumber(source, ref i));
                    continue;
                }

                if (char.IsLetter(c) || c == '_' || c == '$')
                {
                    var start = i;
                    while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_' || source[i] == '.' || source[i] == '$'))
                        i++;
                    tokens.Add(new Token(TokenType.Identifier, source.Substring(start, i - start), start));
                    continue;
                }

                var matched = false;
                foreach (var op in operators)
                {
                    if (string.CompareOrdinal(source, i, op, 0, op.Length) != 0) continue;
                    tokens.Add(new Token(TokenType.Operator, op, i));
                    i += op.Length;
                    matched = true;
                    break;
                }

                if (!matched)
                    throw new ExpressionException($"Unexpected character '{c}' at {i}");
            }

            tokens.Add(new Token(TokenType.End, string.Empty, source.Length));
            return tokens;
        }

        private static Token ReadString(string source, ref int i)
        {
            var quote = source[i];
            var start = i;
            i++;
            var sb = new StringBuilder();
            while (i < source.Length && source[i] != quote)
            {
                if (source[i] == '\\' && i + 1 < source.Length)
                {
                    i++;
                    sb.Append(source[i] switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        _ => source[i]
                    });
                }
                else
                {
                    sb.Append(source[i]);
                }
                i++;
            }

            if (i >= source.Length)
                throw new ExpressionException($"Unclosed string starting at {start}");
            i++; // closing quote
            return new Token(TokenType.String, sb.ToString(), start);
        }

        private static Token ReadNumber(string source, ref int i)
        {
            var start = i;
            while (i < source.Length && (char.IsDigit(source[i]) || source[i] == '.'))
                i++;
            var text = source.Substring(start, i - start);
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                throw new ExpressionException($"Invalid number '{text}' at {start}");
            return new Token(TokenType.Number, text, start, number);
        }
    }
}
