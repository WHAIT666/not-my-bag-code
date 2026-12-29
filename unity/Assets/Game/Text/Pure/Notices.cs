#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace NotMyBag.Text
{
    /// <summary>Divides THIRD-PARTY-NOTICES.txt in its parts: a name between two lines of equal signs, and what follows.</summary>
    public static class Notices
    {
        public static List<(string Name, string Text)> Read(string file)
        {
            var parts = new List<(string, string)>();
            var lines = file.Replace("\r\n", "\n").Split('\n');
            bool IsRule(int i) => i >= 0 && i < lines.Length && lines[i].Length > 9 && lines[i].All(c => c == '=');
            for (var i = 0; i < lines.Length; i++)
            {
                if (!IsRule(i) || !IsRule(i + 2)) continue;
                var end = i + 3;
                while (end < lines.Length && !(IsRule(end) && IsRule(end + 2))) end++;
                parts.Add((lines[i + 1].Trim(), string.Join("\n", lines.Skip(i + 3).Take(end - i - 3)).Trim()));
                i = end - 1;
            }
            return parts;
        }

        /// <summary>Paragraphs, with the lines of each joined again, because the width of a file is not the width of a screen.</summary>
        public static List<string> Paragraphs(string text) =>
            text.Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries).Select(p => string.Join(" ", p.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))).Where(p => p.Trim('-', '=', ' ').Length > 0).ToList();
    }
}
