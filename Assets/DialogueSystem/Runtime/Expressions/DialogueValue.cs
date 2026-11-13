using System;
using System.Globalization;

namespace DialogueSystem
{
    public enum DialogueValueType
    {
        Null,
        Bool,
        Number,
        String
    }

    // Dynamic value used by variables and expressions.
    public readonly struct DialogueValue : IEquatable<DialogueValue>
    {
        public readonly DialogueValueType type;
        public readonly bool boolValue;
        public readonly double numberValue;
        public readonly string stringValue;

        public static readonly DialogueValue Null = default;

        private DialogueValue(DialogueValueType _type, bool _bool, double _number, string _string)
        {
            type = _type;
            boolValue = _bool;
            numberValue = _number;
            stringValue = _string;
        }

        public static DialogueValue FromBool(bool value) => new(DialogueValueType.Bool, value, 0, null);
        public static DialogueValue FromNumber(double value) => new(DialogueValueType.Number, false, value, null);
        public static DialogueValue FromString(string value) => value == null ? Null : new(DialogueValueType.String, false, 0, value);

        public static implicit operator DialogueValue(bool value) => FromBool(value);
        public static implicit operator DialogueValue(int value) => FromNumber(value);
        public static implicit operator DialogueValue(float value) => FromNumber(value);
        public static implicit operator DialogueValue(double value) => FromNumber(value);
        public static implicit operator DialogueValue(string value) => FromString(value);

        //------------- Conversions -------------\\
        public bool IsTruthy => type switch
        {
            DialogueValueType.Bool => boolValue,
            DialogueValueType.Number => numberValue != 0 && !double.IsNaN(numberValue),
            DialogueValueType.String => !string.IsNullOrEmpty(stringValue),
            _ => false
        };

        public bool TryGetNumber(out double number)
        {
            switch (type)
            {
                case DialogueValueType.Number:
                    number = numberValue;
                    return true;
                case DialogueValueType.Bool:
                    number = boolValue ? 1 : 0;
                    return true;
                case DialogueValueType.String:
                    return double.TryParse(stringValue, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
                default:
                    number = 0;
                    return false;
            }
        }

        public double AsNumber => TryGetNumber(out var n) ? n : 0;

        public override string ToString() => type switch
        {
            DialogueValueType.Bool => boolValue ? "true" : "false",
            DialogueValueType.Number => numberValue.ToString(CultureInfo.InvariantCulture),
            DialogueValueType.String => stringValue,
            _ => string.Empty
        };

        // Writes the value as an expression literal ("text", 3, true, null).
        public string ToLiteral() => type switch
        {
            DialogueValueType.String => "\"" + stringValue.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"",
            DialogueValueType.Null => "null",
            _ => ToString()
        };

        // Parses a stored (type, text) pair back to a value.
        public static DialogueValue Parse(DialogueValueType _type, string text) => _type switch
        {
            DialogueValueType.Bool => FromBool(string.Equals(text, "true", StringComparison.OrdinalIgnoreCase)),
            DialogueValueType.Number => FromNumber(double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0),
            DialogueValueType.String => FromString(text ?? string.Empty),
            _ => Null
        };

        //------------- Equality -------------\\
        // Same type compares directly (case sensitive strings). Mixed types compare numerically when possible.
        public bool LooseEquals(DialogueValue other)
        {
            if (type == other.type)
                return Equals(other);
            if (type == DialogueValueType.Null || other.type == DialogueValueType.Null)
                return false;
            if (TryGetNumber(out var a) && other.TryGetNumber(out var b))
                return a == b;
            return ToString() == other.ToString();
        }

        public bool Equals(DialogueValue other)
        {
            if (type != other.type) return false;
            return type switch
            {
                DialogueValueType.Bool => boolValue == other.boolValue,
                DialogueValueType.Number => numberValue == other.numberValue,
                DialogueValueType.String => string.Equals(stringValue, other.stringValue, StringComparison.Ordinal),
                _ => true
            };
        }

        public override bool Equals(object obj) => obj is DialogueValue other && Equals(other);

        public override int GetHashCode() => type switch
        {
            DialogueValueType.Bool => boolValue.GetHashCode(),
            DialogueValueType.Number => numberValue.GetHashCode(),
            DialogueValueType.String => stringValue.GetHashCode(),
            _ => 0
        };
    }
}
