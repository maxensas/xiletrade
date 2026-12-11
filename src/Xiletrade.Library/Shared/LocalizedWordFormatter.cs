using System;
using System.Collections.Generic;
using System.Globalization;

namespace Xiletrade.Library.Shared;

internal static class LocalizedWordFormatter
{
    private sealed record WordForms(string One, string Few, string Many);

    private static readonly Dictionary<string, WordForms> RussianWords = CreateRussianWords();

    /// <summary>
    /// Inflects registered translations only. Unrecognized words and languages retain
    /// the supplied singular/plural forms rather than guessing from their spelling.
    /// </summary>
    internal static string Select(long count, string singular, string plural, CultureInfo culture = null)
    {
        ArgumentNullException.ThrowIfNull(singular);
        ArgumentNullException.ThrowIfNull(plural);
        culture ??= Resources.Resources.Culture ?? CultureInfo.CurrentUICulture;

        if (culture.TwoLetterISOLanguageName is not "ru"
            || !RussianWords.TryGetValue(singular, out var forms)
            || !RussianWords.TryGetValue(plural, out var pluralForms)
            || forms != pluralForms)
        {
            return count is 1 ? singular : plural;
        }

        // Take the remainder before Abs so long.MinValue is supported too.
        var lastHundred = Math.Abs(count % 100);
        var lastDigit = lastHundred % 10;
        string word = lastHundred is >= 11 and <= 14 ? forms.Many
            : lastDigit is 1 ? forms.One
            : lastDigit is >= 2 and <= 4 ? forms.Few : forms.Many;

        if (singular == singular.ToUpperInvariant())
        {
            return word.ToUpper(culture);
        }
        return char.IsUpper(singular[0]) ? char.ToUpper(word[0], culture) + word[1..] : word;
    }

    private static Dictionary<string, WordForms> CreateRussianWords()
    {
        var words = new Dictionary<string, WordForms>(StringComparer.OrdinalIgnoreCase);
        // Keep translations and their morphemes alongside the other locale data.
        var rules = Resources.Resources.ResourceManager.GetString("Grammar001_CountedWordForms",
            CultureInfo.GetCultureInfo("ru-RU")) ?? string.Empty;
        foreach (var row in rules.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = row.Split('|', StringSplitOptions.TrimEntries);
            if (parts.Length < 4)
            {
                continue;
            }
            var forms = new WordForms(parts[0] + parts[1], parts[0] + parts[2], parts[0] + parts[3]);
            if (forms.One.Length is 0 || forms.Few.Length is 0 || forms.Many.Length is 0)
            {
                continue;
            }
            words[forms.One] = words[forms.Few] = words[forms.Many] = forms;
            for (int i = 4; i < parts.Length; i++)
            {
                if (parts[i].Length > 0)
                {
                    words[parts[i]] = forms;
                }
            }
        }
        return words;
    }
}
