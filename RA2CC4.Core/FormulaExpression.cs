using System.Globalization;

namespace RA2CC4.Core;

public sealed class FormulaExpression
{
    private readonly string _text;
    private int _position;
    private string _variableName = "x";
    private double _variableValue;

    private FormulaExpression(string text) => _text = text;

    public static double Evaluate(string expression, double x)
        => Evaluate(expression, "x", x);

    public static double Evaluate(string expression, string variableName, double value)
    {
        if (string.IsNullOrWhiteSpace(expression)) throw new FormatException("Enter a formula first.");
        var parser = new FormulaExpression(expression);
        parser._variableName = variableName;
        parser._variableValue = value;
        var result = parser.ParseExpression();
        parser.White();
        if (parser._position != parser._text.Length) throw parser.Error("Unexpected input");
        if (!double.IsFinite(result)) throw new ArithmeticException("The formula is undefined at this input.");
        return result;
    }

    private double ParseExpression()
    {
        var value = ParseTerm();
        while (true)
        {
            White();
            if (Take('+')) value += ParseTerm();
            else if (Take('-')) value -= ParseTerm();
            else return value;
        }
    }
    private double ParseTerm()
    {
        var value = ParseUnary();
        while (true)
        {
            White();
            if (Take('*')) value *= ParseUnary();
            else if (Take('/')) value /= ParseUnary();
            else if (Take('%')) value %= ParseUnary();
            else if (StartsPrimary()) value *= ParseUnary(); // Desmos-style implicit multiplication: 2x, 2(x+1), xsin(x).
            else return value;
        }
    }
    private double ParseUnary()
    {
        White();
        if (Take('+')) return ParseUnary();
        if (Take('-')) return -ParseUnary();
        return ParsePower();
    }
    private double ParsePower()
    {
        var value = ParsePrimary();
        White();
        if (Take('^')) value = Math.Pow(value, ParseUnary());
        return value;
    }
    private double ParsePrimary()
    {
        White();
        if (Take('('))
        {
            var value = ParseExpression();
            White();
            if (!Take(')')) throw Error("Expected ')'");
            return value;
        }
        if (_position < _text.Length && (char.IsDigit(_text[_position]) || _text[_position] == '.'))
        {
            var start = _position++;
            while (_position < _text.Length && (char.IsDigit(_text[_position]) || _text[_position] == '.')) _position++;
            if (_position < _text.Length && (_text[_position] == 'e' || _text[_position] == 'E'))
            {
                var exponent = _position++;
                if (_position < _text.Length && (_text[_position] == '+' || _text[_position] == '-')) _position++;
                var digits = _position;
                while (_position < _text.Length && char.IsDigit(_text[_position])) _position++;
                if (digits == _position) _position = exponent;
            }
            if (!double.TryParse(_text[start.._position], NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) throw Error("Invalid number");
            return number;
        }
        if (_position < _text.Length && char.IsLetter(_text[_position]))
        {
            var start = _position++;
            while (_position < _text.Length && char.IsLetter(_text[_position])) _position++;
            var name = _text[start.._position].ToLowerInvariant();
            if (name == _variableName) return _variableValue;
            if (name == "pi") return Math.PI;
            if (name == "e") return Math.E;
            White();
            if (!Take('(')) throw Error($"Unknown variable or missing function call '{name}'");
            var first = ParseExpression();
            White();
            double second = 0;
            var hasSecond = Take(',');
            if (hasSecond) second = ParseExpression();
            White();
            if (!Take(')')) throw Error("Expected ')' after function argument");
            return name switch
            {
                "sin" => Math.Sin(first), "cos" => Math.Cos(first), "tan" => Math.Tan(first),
                "asin" => Math.Asin(first), "acos" => Math.Acos(first), "atan" => Math.Atan(first),
                "sqrt" => Math.Sqrt(first), "abs" => Math.Abs(first), "ln" => Math.Log(first),
                "log" => hasSecond ? Math.Log(first, second) : Math.Log10(first),
                "exp" => Math.Exp(first), "floor" => Math.Floor(first), "ceil" => Math.Ceiling(first),
                "min" when hasSecond => Math.Min(first, second), "max" when hasSecond => Math.Max(first, second),
                _ => throw Error($"Unknown function or invalid arguments '{name}'")
            };
        }
        throw Error("Expected a number, x, or function");
    }
    private void White() { while (_position < _text.Length && char.IsWhiteSpace(_text[_position])) _position++; }
    private bool StartsPrimary() { White(); return _position < _text.Length && (_text[_position] == '(' || char.IsDigit(_text[_position]) || _text[_position] == '.' || char.IsLetter(_text[_position])); }
    private bool Take(char value) { if (_position >= _text.Length || _text[_position] != value) return false; _position++; return true; }
    private FormatException Error(string message) => new($"{message} at character {_position + 1}.");
}
