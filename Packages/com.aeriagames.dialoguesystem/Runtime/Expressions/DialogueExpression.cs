using System.Collections.Generic;
using UnityEngine;

namespace DialogueSystem.Expressions
{
    // Parses (with cache) and evaluates expression strings.
    public static class DialogueExpression
    {
        private static readonly Dictionary<string, Expr> cache = new();
        private static readonly HashSet<string> reportedErrors = new();

        public static bool TryParse(string source, out Expr expr, out string error)
        {
            error = null;
            if (source != null && cache.TryGetValue(source, out expr))
                return true;
            try
            {
                expr = ExpressionParser.Parse(source);
                cache[source] = expr;
                return true;
            }
            catch (ExpressionException e)
            {
                expr = null;
                error = e.Message;
                return false;
            }
        }

        // Returns Null and logs once when the expression is invalid.
        public static DialogueValue Evaluate(string source, IVariableResolver resolver, Object context = null)
        {
            if (!TryParse(source, out var expr, out var error))
            {
                if (reportedErrors.Add(source ?? string.Empty))
                    Debug.LogWarning($"[Dialogue] Invalid expression \"{source}\": {error}", context);
                return DialogueValue.Null;
            }
            return expr.Evaluate(resolver);
        }

        public static bool EvaluateBool(string source, IVariableResolver resolver, Object context = null)
            => Evaluate(source, resolver, context).IsTruthy;

        // Variable names used by an expression. Empty when it does not parse.
        public static List<string> GetVariables(string source)
        {
            var names = new List<string>();
            if (TryParse(source, out var expr, out _))
                expr.CollectVariables(names);
            return names;
        }
    }
}
