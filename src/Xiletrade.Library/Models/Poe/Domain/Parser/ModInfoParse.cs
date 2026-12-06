using Raffinert.FuzzySharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xiletrade.Library.Models.Application.Configuration.DTO;
using Xiletrade.Library.Models.Application.Configuration.DTO.Extension;
using Xiletrade.Library.Models.Poe.Contract.Extension;
using Xiletrade.Library.Services;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;

namespace Xiletrade.Library.Models.Poe.Domain.Parser;

internal sealed record ModInfoParse : ModInfo
{
    private readonly ItemData _item;
    /// <summary>Using with Levenshtein parser</summary>
    private int LevenshteinDistanceDivider => _item.Flag.Tablet ? 5 : 8; // old val: 6

    internal string ParsedMod { get; }
    internal bool IsNegative { get; }

    /// <summary>
    /// Parse Static And Negative Mod
    /// </summary>
    /// <param name="dm"></param>
    /// <param name="mod"></param>
    internal ModInfoParse(DataManagerService dm, ItemData item, string mod) : base(dm, mod)
    {
        _item = item;
        ParsedMod = mod;

        // '/' separated variants read on spans : strings only allocated for the variant found
        ReadOnlySpan<char> reducedVariants = Resources.Resources.General102_reduced;
        ReadOnlySpan<char> increasedVariants = Resources.Resources.General101_increased;
        if (reducedVariants.Count('/') != increasedVariants.Count('/'))
        {
            return;
        }

        // stat not in the filters, opposite stat found : negative value
        // "10% reduced Cast Speed" => "-10% increased Cast Speed"
        // "50% increased Effect of Curses on you" => "-50% reduced Effect of Curses on you"
        // "Bleeding on you expires 75% slower while Moving" => "Bleeding on you expires -75% faster while Moving"
        if (TryParseOpposite(reducedVariants, increasedVariants, out string parsedMod, out string modKind)
            || TryParseOpposite(increasedVariants, reducedVariants, out parsedMod, out modKind))
        {
            IsNegative = true;
            ParsedMod = parsedMod ?? ParsedMod;
            ModKind = modKind;
        }
    }

    /// <summary>
    /// Mod not found in the filters with a word of <paramref name="fromVariants"/> but found with the opposite word of <paramref name="toVariants"/> :
    /// values become negative.
    /// </summary>
    /// <param name="parsedMod">Mod with its negative values, null when the mod has no value.</param>
    /// <param name="modKind">Opposite mod kind, '#' preceded by '-'.</param>
    private bool TryParseOpposite(ReadOnlySpan<char> fromVariants, ReadOnlySpan<char> toVariants, out string parsedMod, out string modKind)
    {
        parsedMod = null;
        modKind = null;

        var toRanges = toVariants.Split('/');
        foreach (Range fromRange in fromVariants.Split('/'))
        {
            toRanges.MoveNext();
            if (!ModKind.Contain(fromVariants[fromRange]))
            {
                continue;
            }
            if (IsKindFilter) // mod found as it is
            {
                return false;
            }

            string modOpposite = ModKind.Replace(fromVariants[fromRange].ToString(), toVariants[toRanges.Current].ToString());
            if (!_dm.Filter.ContainModifier(modOpposite)) // opposite mod not found
            {
                continue;
            }

            if (Match.Count > 0)
            {
                StringBuilder sb = new(modOpposite.Length + Match.Count * 4);
                int matchIndex = 0;
                foreach (char c in modOpposite)
                {
                    if (c is '#' && matchIndex < Match.Count)
                    {
                        sb.Append('-').Append(Match[matchIndex++].ValueSpan);
                        continue;
                    }
                    sb.Append(c);
                }
                if (matchIndex > 0)
                {
                    parsedMod = sb.ToString();
                }
            }
            modKind = modOpposite.Replace("#", "-#");
            return true;
        }
        return false;
    }

    internal string ParseBasedOnItemFlag()
    {
        if (_item.Flag.Area.Chronicle && TryResolveChronicleMod(out string chronicleMod))
        {
            return chronicleMod;
        }

        return _item.Flag.Weapon.IsWeapon || _item.Flag.Armour.IsArmour ? ParseWeaponAndShieldStats() : ParsedMod;
    }

    internal bool TryParseLayers(ModInfo nextMod, ItemData item, out string returnMod, out bool skipNextLine)
    {
        returnMod = string.Empty;
        skipNextLine = false;

        if (TryParseMultiline(nextMod, out string multiLineMod))
        {
            returnMod = multiLineMod;
            skipNextLine = true;
            return true;
        }
        var intermediateMod = TryParseWithRules(out string ruleMod) ? ruleMod
            : IsKindFilter ? ModKind
            : ParseWithLevenshtein();
        if (ModKind != intermediateMod)
        {
            var multiLineRule = ruleMod.Length > 0 && ruleMod.Contain("\n");
            returnMod = ReplaceHashes(Match, nextMod.Match, intermediateMod, multiLineRule);
            return true;
        }
        return false;
    }

    private bool TryParseMultiline(ModInfo nextMod, out string multiLineMod)
    {
        multiLineMod = string.Empty;

        if (ModKind.Length is 0 || nextMod.ModKind.Length is 0)
        {
            return false;
        }

        // computed once (ReplaceHashes on each access)
        var kindWithMatch = ModKindWithMatch;
        var nextKindWithMatch = nextMod.ModKindWithMatch;

        var maxLength = Math.Max(ModKind.Length, kindWithMatch.Length) + 
            Math.Max(nextMod.ModKind.Length, nextKindWithMatch.Length) + 1;

        Span<char> buffer = stackalloc char[maxLength];

        // without numeric values for current and next mod
        var length = MergeMods(buffer, ModKind, nextMod.ModKind);
        if (_dm.Filter.ContainModifier(buffer[..length]))
        {
            multiLineMod = ReplaceHashes(Match, nextMod.Match, buffer[..length].ToString(), multiLine: true);
            return true;
        }

        // with numeric value for current and next mod
        length = MergeMods(buffer, kindWithMatch, nextKindWithMatch);
        if (_dm.Filter.ContainModifier(buffer[..length]))
        {
            multiLineMod = buffer[..length].ToString();
            return true;
        }

        // current without numeric value and next mod with
        length = MergeMods(buffer, ModKind, nextKindWithMatch);
        if (_dm.Filter.ContainModifier(buffer[..length]))
        {
            multiLineMod = ReplaceHashes(Match, null, buffer[..length].ToString());
            return true;
        }

        // current with numeric value and next mod without
        length = MergeMods(buffer, kindWithMatch, nextMod.ModKind);
        if (_dm.Filter.ContainModifier(buffer[..length]))
        {
            multiLineMod = ReplaceHashes(Match, nextMod.Match, buffer[..length].ToString(), multiLine: true);
            return true;
        }

        return false;
    }

    private static int MergeMods(Span<char> destination, ReadOnlySpan<char> current, ReadOnlySpan<char> next)
    {
        current.CopyTo(destination);
        destination[current.Length] = '\n';
        next.CopyTo(destination[(current.Length + 1)..]);
        return current.Length + next.Length + 1;
    }

    // private
    private string ParseWeaponAndShieldStats()
    {
        string delimiter = _item.Lang is not Lang.Korean ? " " : string.Empty;
        string kind = IsNegative ? ModKind.Replace("-", string.Empty) : ModKind;
        string kindPositive = kind.Replace("#%", "+#%"); // fix (block on staff) to test longterm

        // no local text in the filters for this mod : hash lookups instead of a scan of all the entries for each stat
        if (!ContainsLocalText(kind, delimiter) && !ContainsLocalText(kindPositive, delimiter))
        {
            return ParsedMod;
        }

        foreach (string stat in GetLocalStats())
        {
            var modText = _dm.Filter.GetFilterDataEntry(stat, sequenceEquality: false)?.Text;
            if (modText is null)
                continue;

            var suffix = stat switch
            {
                Strings.StatPoe1.Generic.Block => Resources.Resources.General024_Shields,
                Strings.StatPoe1.Generic.BlockStaffWeapon => Resources.Resources.General025_Staves,
                _ => Resources.Resources.General023_Local
            };
            if (IsLocalText(modText, kind, delimiter, suffix) || IsLocalText(modText, kindPositive, delimiter, suffix))
            {
                return string.Concat(ParsedMod, delimiter, suffix);
            }
        }

        return ParsedMod;
    }

    // order kept : first found is used
    private IEnumerable<string> GetLocalStats()
    {
        if (_item.Flag.Weapon.IsWeapon)
        {
            if (_item.Flag.Weapon.IsStave)
            {
                yield return Strings.StatPoe1.Generic.BlockStaffWeapon;
            }
            var isBloodlust = _item.Flag.Rarity.Unique && _dm.Words.MatchNameEn(Strings.Unique.Hezmana, _item.Name);
            foreach (var stat in Strings.StatPoe1.Generic.WeaponLocalStats)
            {
                if (!isBloodlust || stat is not Strings.StatPoe1.Generic.LifeLeech)
                {
                    yield return stat;
                }
            }
        }
        if (_item.Flag.Armour.IsArmour)
        {
            if (_item.Flag.Offhand.Shield)
            {
                yield return Strings.StatPoe1.Generic.Block;
            }
            foreach (var stat in Strings.StatPoe1.Generic.ArmourLocalStats)
            {
                yield return stat;
            }
        }
    }

    // text == kind + delimiter + suffix, without building the string
    private static bool IsLocalText(ReadOnlySpan<char> text, ReadOnlySpan<char> kind, ReadOnlySpan<char> delimiter, ReadOnlySpan<char> suffix)
        => text.Length == kind.Length + delimiter.Length + suffix.Length
        && text.StartsWith(kind) && text[kind.Length..].StartsWith(delimiter) && text.EndsWith(suffix);

    // kind + delimiter + one of the local suffixes (Local, Shields, Staves) in the filters, written on the stack
    private bool ContainsLocalText(ReadOnlySpan<char> kind, ReadOnlySpan<char> delimiter)
    {
        ReadOnlySpan<string> suffixes = [Resources.Resources.General023_Local,
            Resources.Resources.General024_Shields, Resources.Resources.General025_Staves];
        Span<char> buffer = stackalloc char[256];
        foreach (string suffix in suffixes)
        {
            int length = kind.Length + delimiter.Length + suffix.Length;
            if (length > buffer.Length)
            {
                return true; // unusual length : no quick exit
            }
            kind.CopyTo(buffer);
            delimiter.CopyTo(buffer[kind.Length..]);
            suffix.AsSpan().CopyTo(buffer[(kind.Length + delimiter.Length)..]);
            if (_dm.Filter.ContainModifier(buffer[..length]))
            {
                return true;
            }
        }
        return false;
    }

    private bool TryResolveChronicleMod(out string result)
    {
        result = string.Empty;
        var entry = _dm.Filter.FindPseudoEntryContainingMod(ParsedMod);
        if (entry is not null)
        {
            result = entry.Text;
            return true;
        }
        // Done after to prevent new bug if filters are fixed/translated in future
        if (ParsedMod == Resources.Resources.General068_ApexAtzoatl && _item.Lang is not (Lang.Korean or Lang.Taiwanese))
        {
            var enMod = Resources.Resources.ResourceManager
                .GetEnglish(nameof(Resources.Resources.General068_ApexAtzoatl));
            if (_dm.Filter.FindPseudoEntryContainingMod(enMod) is var fallback && fallback is not null)
            {
                result = fallback.Text;
                return true;
            }
        }
        return false;
    }

    private string ParseWithLevenshtein()
    {
        var closestMatch = string.Empty;
        var bestDistance = int.MaxValue;
        int maxDistance = Math.Max(1, ModKind.Length / LevenshteinDistanceDivider);

        using Levenshtein lev = new(ModKind);

        foreach (var entry in _dm.Filter.EnumerateEntries())
        {
            if (Math.Abs(entry.Text.Length - ModKind.Length) > maxDistance)
                continue;

            var distance = lev.DistanceFrom(entry.Text);

            if (distance > maxDistance)
                continue;

            if (distance < bestDistance)
            {
                bestDistance = distance;
                closestMatch = entry.Text;

                if (distance is 0)
                    break;
            }
        }

        if (closestMatch.Length > 0)
        {
            return closestMatch;
        }

        return ModKind;
    }

    private bool TryParseWithRules(out string returnMod)
    {
        returnMod = string.Empty;

        ModOption parseEntry = null;
        foreach (var parse in _dm.Parser.Mods)
        {
            if (!parse.Disabled && (ModKind.Contain(parse.Old) && parse.Replace is Strings.Word.contains
                || ModKind == parse.Old && parse.Replace is Strings.Word.equals))
            {
                parseEntry = parse;
                break;
            }
        }
        if (parseEntry is null)
        {
            return false;
        }

        // string.Replace : all ordinal occurrences, as StringBuilder.Replace
        returnMod = parseEntry.Replace is Strings.Word.contains ? ModKind.Replace(parseEntry.Old, parseEntry.New)
            : parseEntry.Replace is Strings.Word.equals ? parseEntry.New
            : ModKind; // should never go here
        return true;
    }
}