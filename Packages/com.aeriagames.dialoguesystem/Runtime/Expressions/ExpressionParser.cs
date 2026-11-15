using System;
using System.Collections.Generic;

namespace DialogueSystem.Expressions
{
    public interface IVariableResolver
    {
        bool TryGetVariable(string name, out DialogueValue value);
    }

    //------------- AST -------------\\
    public abstract class Expr
    {
        public abstract DialogueValue Evaluate(IVariableResolver resolver);
        public virtual void CollectVariables(ICollection<string> names) { }
    }

    public sealed class LiteralExpr : Expr
    {
        public readonly DialogueValue value;
        public LiteralExpr(DialogueValue _value) => value = _value;
        public override DialogueValue Evaluate(IVariableResolver resolver) => value;
    }

    public sealed class VariableExpr : Expr
    {
        public readonly string name;
        public VariableExpr(string _name) => name = _name;

        public override DialogueValue Evaluate(IVariableResolver resolver)
            => resolver != null && resolver.TryGetVariable(name, out var value) ? value : DialogueValue.Null;

        public override void CollectVariables(ICollection<string> names) => names.Add(name);
    }

    public sealed class UnaryExpr : Expr
    {
        private readonly string op;
        private readonly Expr operand;

        public UnaryExpr(string _op, Expr _operand)
        {
            op = _op;
            operand = _operand;
        }

        public override DialogueValue Evaluate(IVariableResolver resolver)
        {
            var value = operand.Evaluate(resolver);
            return op switch
            {
                "!" => DialogueValue.FromBool(!value.IsTruthy),
                "-" => DialogueValue.FromNumber(-value.AsNumber),
                _ => DialogueValue.FromNumber(value.AsNumber)
            };
        }

        public override void CollectVariables(ICollection<string> names) => operand.CollectVariables(names);
    }

    public sealed class BinaryExpr : Expr
    {
        private readonly string op;
        private readonly Expr left;
        private readonly Expr right;

        public BinaryExpr(string _op, Expr _left, Expr _right)
        {
            op = _op;
            left = _left;
            right = _right;
        }

        public override DialogueValue Evaluate(IVariableResolver resolver)
        {
            // Short circuit logic operators.
            if (op == "&&")
                return left.Evaluate(resolver).IsTruthy && right.Evaluate(resolver).IsTruthy;
            if (op == "||")
                return left.Evaluate(resolver).IsTruthy || right.Evaluate(resolver).IsTruthy;

            var a = left.Evaluate(resolver);
            var b = right.Evaluate(resolver);
            return Apply(op, a, b);
        }

        public static DialogueValue Apply(string op, DialogueValue a, DialogueValue b)
        {
            switch (op)
            {
                case "==": return a.LooseEquals(b);
                case "!=": return !a.LooseEquals(b);
                case "===": return a.Equals(b);
                case "!==": return !a.Equals(b);
                case "<": return Compare(a, b) < 0;
                case ">": return Compare(a, b) > 0;
                case "<=": return Compare(a, b) <= 0;
                case ">=": return Compare(a, b) >= 0;
                case "+":
                    if (a.type == DialogueValueType.String || b.type == DialogueValueType.String)
                        return a.ToString() + b.ToString();
                    return a.AsNumber + b.AsNumber;
                case "-": return a.AsNumber - b.AsNumber;
                case "*": return a.AsNumber * b.AsNumber;
                case "/": return b.AsNumber == 0 ? 0 : a.AsNumber / b.AsNumber;
                case "%": return b.AsNumber == 0 ? 0 : a.AsNumber % b.AsNumber;
                default: throw new ExpressionException($"Unknown operator '{op}'");
            }
        }

        private static int Compare(DialogueValue a, DialogueValue b)
        {
            if (a.TryGetNumber(out var x) && b.TryGetNumber(out var y))
                return x.CompareTo(y);
            return string.CompareOrdinal(a.ToString(), b.ToString());
        }

        public override void CollectVariables(ICollection<string> names)
        {
            left.CollectVariables(names);
            right.CollectVariables(names);
        }
    }

    //------------- Parser -------------\\
    // Recursive descent parser. Precedence (low to high): || && equality comparison additive multiplicative unary.
    // Also accepts 'and', 'or', 'not' keywords and a single '=' as equality.
    public class ExpressionParser
    {
        private readonly List<Token> tokens;
        private int index;

        private ExpressionParser(List<Token> _tokens) => tokens = _tokens;

        public static Expr Parse(string source)
        {
            if (string.IsNullOrWhiteSpace(source))
                throw new ExpressionException("Expression is empty");
            var parser = new ExpressionParser(ExpressionTokenizer.Tokenize(source));
            var expr = parser.ParseOr();
            if (parser.Peek.type != TokenType.End)
                throw new ExpressionException($"Unexpected {parser.Peek} at {parser.Peek.position}");
            return expr;
        }

        private Token Peek => tokens[index];
        private Token Next() => tokens[index++];

        private bool Match(params string[] ops)
        {
            var token = Peek;
            if (token.type != TokenType.Operator && token.type != TokenType.Identifier) return false;
            foreach (var op in ops)
            {
                if (token.text != op) continue;
                index++;
                return true;
            }
            return false;
        }

        private Expr ParseOr()
        {
            var expr = ParseAnd();
            while (Match("||", "or"))
                expr = new BinaryExpr("||", expr, ParseAnd());
            return expr;
        }

        private Expr ParseAnd()
        {
            var expr = ParseEquality();
            while (Match("&&", "and"))
                expr = new BinaryExpr("&&", expr, ParseEquality());
            return expr;
        }

        private Expr ParseEquality()
        {
            var expr = ParseComparison();
            while (true)
            {
                var op = Peek.text;
                if (!Match("===", "!==", "==", "!=", "=")) return expr;
                if (op == "=") op = "==";
                expr = new BinaryExpr(op, expr, ParseComparison());
            }
        }

        private Expr ParseComparison()
        {
            var expr = ParseAdditive();
            while (true)
            {
                var op = Peek.text;
                if (!Match("<=", ">=", "<", ">")) return expr;
                expr = new BinaryExpr(op, expr, ParseAdditive());
            }
        }

        private Expr ParseAdditive()
        {
            var expr = ParseMultiplicative();
            while (true)
            {
                var op = Peek.text;
                if (!Match("+", "-")) return expr;
                expr = new BinaryExpr(op, expr, ParseMultiplicative());
            }
        }

        private Expr ParseMultiplicative()
        {
            var expr = ParseUnary();
            while (true)
            {
                var op = Peek.text;
                if (!Match("*", "/", "%")) return expr;
                expr = new BinaryExpr(op, expr, ParseUnary());
            }
        }

        private Expr ParseUnary()
        {
            var op = Peek.text;
            if (Match("!", "not")) return new UnaryExpr("!", ParseUnary());
            if (Match("-", "+")) return new UnaryExpr(op, ParseUnary());
            return ParsePrimary();
        }

        private Expr ParsePrimary()
        {
            var token = Next();
            switch (token.type)
            {
                case TokenType.Number:
                    return new LiteralExpr(DialogueValue.FromNumber(token.number));
                case TokenType.String:
                    return new LiteralExpr(DialogueValue.FromString(token.text));
                case TokenType.Identifier:
                    return token.text switch
                    {
                        "true" => new LiteralExpr(DialogueValue.FromBool(true)),
                        "false" => new LiteralExpr(DialogueValue.FromBool(false)),
                        "null" or "undefined" => new LiteralExpr(DialogueValue.Null),
                        _ => new VariableExpr(token.text)
                    };
                case TokenType.LeftParen:
                    var inner = ParseOr();
                    if (Next().type != TokenType.RightParen)
                        throw new ExpressionException($"Missing ')' at {token.position}");
                    return inner;
                default:
                    throw new ExpressionException($"Unexpected {token} at {token.position}");
            }
        }
    }
}
