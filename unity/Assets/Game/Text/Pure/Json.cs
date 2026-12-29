#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NotMyBag.Text
{
    /// <summary>
    /// Reads JSON into dictionaries, lists, strings, numbers (double) and bools. Unity's own reader needs a class with fixed names, and so
    /// cannot read a file whose names are keys. Anything wrong is a FormatException, never another error. Writes the same kinds of things.
    /// </summary>
    public static class Json
    {
        // A damaged file full of brackets must not use up the stack, because nobody can catch that.
        private const int Deepest = 32;

        public static object? Read(string text)
        {
            var at = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0;
            var value = Value(text, ref at, 0);
            if (Next(text, ref at) != '\0' || at < text.Length) throw Wrong(at);
            return value;
        }

        private static object? Value(string text, ref int at, int depth)
        {
            if (depth > Deepest) throw Wrong(at);
            switch (Next(text, ref at))
            {
                case '{':
                    var map = new Dictionary<string, object?>();
                    for (var more = Opens(text, ref at, '}'); more; more = Continues(text, ref at, '}'))
                    {
                        if (Next(text, ref at) != '"') throw Wrong(at);
                        var name = Quoted(text, ref at);
                        if (Next(text, ref at) != ':') throw Wrong(at);
                        at++;
                        if (!map.TryAdd(name, Value(text, ref at, depth + 1))) throw new FormatException($"\"{name}\" is there twice");
                    }
                    return map;
                case '[':
                    var list = new List<object?>();
                    for (var more = Opens(text, ref at, ']'); more; more = Continues(text, ref at, ']')) list.Add(Value(text, ref at, depth + 1));
                    return list;
                case '"': return Quoted(text, ref at);
                default: return Word(text, ref at);
            }
        }

        private static char Next(string text, ref int at)
        {
            while (at < text.Length && " \t\r\n".IndexOf(text[at]) >= 0) at++;
            return at < text.Length ? text[at] : '\0';
        }

        /// <returns>False when it closes at once.</returns>
        private static bool Opens(string text, ref int at, char close)
        {
            at++;
            if (Next(text, ref at) != close) return true;
            at++;
            return false;
        }

        private static bool Continues(string text, ref int at, char close)
        {
            var c = Next(text, ref at);
            if (c != ',' && c != close) throw Wrong(at);
            at++;
            return c == ',';
        }

        private static string Quoted(string text, ref int at)
        {
            var result = new StringBuilder();
            for (at++; at < text.Length; at++)
            {
                if (text[at] == '"')
                {
                    at++;
                    return result.ToString();
                }
                if (text[at] != '\\')
                {
                    result.Append(text[at]);
                    continue;
                }
                if (++at >= text.Length) break;
                var plain = "\"\\/bfnrt".IndexOf(text[at]);
                if (plain >= 0) result.Append("\"\\/\b\f\n\r\t"[plain]);
                else if (text[at] == 'u' && at + 4 < text.Length && ushort.TryParse(text.Substring(at + 1, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                {
                    result.Append((char)code);
                    at += 4;
                }
                else throw Wrong(at);
            }
            throw Wrong(at);
        }

        private static object? Word(string text, ref int at)
        {
            var from = at;
            while (at < text.Length && " \t\r\n,:]}[{\"".IndexOf(text[at]) < 0) at++;
            var word = text.Substring(from, at - from);
            if (word == "true") return true;
            if (word == "false") return false;
            if (word == "null") return null;
            if (double.TryParse(word, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var number) && !double.IsNaN(number)) return number;
            throw Wrong(from);
        }

        /// <summary>One line for each value, so that a person can read the file.</summary>
        public static string Write(object? value)
        {
            var result = new StringBuilder();
            Write(value, result, "\n");
            return result.Append('\n').ToString();
        }

        private static void Write(object? value, StringBuilder to, string newLine)
        {
            switch (value)
            {
                case Dictionary<string, object?> map:
                    var between = "{";
                    foreach (var pair in map)
                    {
                        to.Append(between).Append(newLine).Append("  ");
                        Quote(pair.Key, to);
                        to.Append(": ");
                        Write(pair.Value, to, newLine + "  ");
                        between = ",";
                    }
                    to.Append(map.Count == 0 ? "{}" : newLine + "}");
                    break;
                case string text: Quote(text, to); break;
                case bool yes: to.Append(yes ? "true" : "false"); break;
                case int whole: to.Append(whole.ToString(CultureInfo.InvariantCulture)); break;
                // JSON has no word for what is not a number.
                case float number when !float.IsNaN(number) && !float.IsInfinity(number): to.Append(number.ToString("R", CultureInfo.InvariantCulture)); break;
                default: to.Append("null"); break;
            }
        }

        private static void Quote(string text, StringBuilder to)
        {
            to.Append('"');
            foreach (var c in text)
                if (c == '"' || c == '\\') to.Append('\\').Append(c);
                else if (c < ' ') to.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else to.Append(c);
            to.Append('"');
        }

        private static FormatException Wrong(int at) => new FormatException($"Not JSON at character {at}");
    }
}
