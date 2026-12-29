#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NotMyBag.Text
{
    /// <summary>
    /// Every phrase that the player reads, in the language of the game: Say.Of("viagem.give", ("item", item), ("person", name)).
    /// The phrases are in content/texts, one file for each screen. TextTests holds the code and the files to each other.
    /// In a phrase, {coins} is a value, {coins|coin|coins} chooses a word by the number, and {^bag} starts with a capital letter.
    /// </summary>
    public static class Say
    {
        public const string English = "en", Portugal = "pt-PT", Brazil = "pt-BR";

        private static readonly Dictionary<string, Dictionary<string, string>> Phrases = new Dictionary<string, Dictionary<string, string>>();
        private static string _language = English;

        public static IReadOnlyList<string> Languages { get; } = new[] { English, Portugal, Brazil };

        /// <summary>After a change of language. A screen that keeps its words must ask for them again.</summary>
        public static event Action? Changed;

        public static string Language
        {
            get => _language;
            set
            {
                if (value == _language || Array.IndexOf((string[])Languages, value) < 0) return;
                _language = value;
                Changed?.Invoke();
            }
        }

        /// <summary>The keys that were loaded.</summary>
        public static IReadOnlyCollection<string> Keys => Phrases.Keys;

        /// <summary>Adds one file. The same key again replaces the phrase.</summary>
        public static void Load(string json)
        {
            foreach (var pair in (Dictionary<string, object?>)Json.Read(json)!)
            {
                var phrase = Phrases[pair.Key] = new Dictionary<string, string>();
                foreach (var language in (Dictionary<string, object?>)pair.Value!) phrase[language.Key] = (string)language.Value!;
            }
        }

        /// <summary>Never fails, because it runs while the screen is drawn: without a phrase it returns the key.</summary>
        public static string Of(string key, params (string Name, object Value)[] values)
        {
            if (!Phrases.TryGetValue(key, out var phrase) || !(phrase.TryGetValue(_language, out var text) || phrase.TryGetValue(English, out text))) return key;
            return values.Length == 0 ? text : Fill(text, values);
        }

        // Once from left to right, so braces in somebody's name stay as they are.
        private static string Fill(string text, (string Name, object Value)[] values)
        {
            var result = new StringBuilder();
            var at = 0;
            while (at < text.Length)
            {
                int open = text.IndexOf('{', at), close = open < 0 ? -1 : text.IndexOf('}', open);
                if (close < 0) break;
                result.Append(text, at, open - at);
                at = close + 1;
                var parts = text.Substring(open + 1, close - open - 1).Split('|');
                var capital = parts[0].StartsWith("^", StringComparison.Ordinal);
                var index = Array.FindIndex(values, v => v.Name == (capital ? parts[0].Substring(1) : parts[0]));
                if (index < 0)
                {
                    result.Append(text, open, at - open);
                    continue;
                }
                var value = values[index].Value;
                var word = parts.Length == 3 ? parts[value is int count && (count == 1 || count == -1) ? 1 : 2] : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
                result.Append(capital && word.Length > 0 ? char.ToUpperInvariant(word[0]) + word.Substring(1) : word);
            }
            return result.Append(text, at, text.Length - at).ToString();
        }

        /// <summary>The language to start with: the one the player chose, or Steam's for this game, or the one of Windows.</summary>
        /// <param name="steam">As Steam writes it, such as "brazilian". Null without Steam.</param>
        /// <param name="system">As in "pt-BR".</param>
        public static string First(string? chosen, string? steam, string system)
        {
            foreach (var language in Languages) if (language == chosen) return language;
            if (!string.IsNullOrEmpty(steam)) return steam == "portuguese" ? Portugal : steam == "brazilian" ? Brazil : English;
            if (system.Equals(Brazil, StringComparison.OrdinalIgnoreCase)) return Brazil;
            return system.StartsWith("pt", StringComparison.OrdinalIgnoreCase) ? Portugal : English;
        }
    }
}
