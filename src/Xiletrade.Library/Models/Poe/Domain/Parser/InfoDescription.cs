using System;
using System.Buffers;
using Xiletrade.Library.Shared;

namespace Xiletrade.Library.Models.Poe.Domain.Parser;

public sealed record InfoDescription
{
    internal bool IsPoeItem { get; }
    internal string[] Item { get; }

    internal string SecondHeader
    {
        get
        {
            if (Item is null || Item.Length < 2)
            {
                return null;
            }
            ReadOnlySpan<char> span = Item[1].AsSpan();
            int start = span.IdxOf("\r\n");
            if (start < 0)
            {
                return null;
            }
            span = span[(start + 2)..];
            int end = span.IdxOf("\r\n");
            return (end >= 0 ? span[..end] : span).ToString();
        }
    }

    public InfoDescription(ReadOnlySpan<char> itemText)
    {
        Item = NormalizeItemText(itemText);

        // Fix if item class is not provided
        // Should never happen but GGG can forget for new items (remember uncut gems)
        if (Item[0].StartWith(Resources.Resources.General004_Rarity))
        {
            Item[0] = $"{Resources.Resources.General126_ItemClassPrefix}{" "}{Strings.NullClass}{Strings.CRLF}{Item[0]}";
        }

        IsPoeItem = Item.Length > 1 && Item[0].StartWith(Resources.Resources.General126_ItemClassPrefix);
    }

    /// <summary>
    /// Normalize CR/LF line endings, remove "()" and zero width characters, ParseBracketMod [..|..]
    /// </summary>
    /// <param name="input"></param>
    /// <returns>String array : splited string by 'Strings.ItemInfoDelimiter'</returns>
    private static string[] NormalizeItemText(ReadOnlySpan<char> input)
    {
        // on the stack when the text is small (as the next buffer), pooled otherwise
        int capacity = input.Length * 2;
        char[] rented = null;
        Span<char> buffer = capacity <= 2048 ? stackalloc char[capacity] : (rented = ArrayPool<char>.Shared.Rent(capacity));
        int len = 0;

        // 1. Normalize + remove "()" and zero width characters + CRLF line endings
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];

            // remove zero width characters : invisible, they make the mods differ from the filters
            // (U+200B before the support name of imbued gems : "Supported by Level 1 \u200BDecay")
            if (c.IsZeroWidth())
            {
                continue;
            }

            // remove "()"
            if (c is '(' && i + 1 < input.Length && input[i + 1] is ')')
            {
                i++;
                continue;
            }

            // INFO : some "\r" are missing while copying directly from the game, not from website copy
            // normalize line endings
            if (c is '\r')
            {
                if (i + 1 < input.Length && input[i + 1] is '\n')
                {
                    buffer[len++] = '\r';
                    buffer[len++] = '\n';
                    i++;
                }
                else
                {
                    // we keep lonely '\r' as is
                    buffer[len++] = '\r';
                }
                continue;
            }
            /*
            // Normalize lonely '\r'
            if (c is '\r')
            {
                if (i + 1 < input.Length && input[i + 1] is '\n')
                {
                    buffer[len++] = '\r';
                    buffer[len++] = '\n';
                    i++;
                    continue;
                }

                buffer[len++] = '\r';
                buffer[len++] = '\n';
                continue;
            }
            */

            if (c is '\n')
            {
                buffer[len++] = '\r';
                buffer[len++] = '\n';
                continue;
            }

            buffer[len++] = c;
        }

        Span<char> span = buffer[..len];

        // 2. INLINE ParseBracketMod (direct merging, no strings)
        Span<char> bracketParsed = span.Length <= 2048 
            ? stackalloc char[span.Length] : new char[span.Length];
        int write = 0;
        int j = 0;

        ReadOnlySpan<char> cannotUse = Resources.Resources.General246_CannotUse;
        while (j < span.Length)
        {
            // skip General246_CannotUse variants with delimiter
            if (span[..j].EndsWith(Strings.CRLF))
            {
                int skip = GetSkipLength(span[j..], cannotUse, withDelimiter: true);
                if (skip > 0)
                {
                    j += skip;
                    continue;
                }
            }

            if (span[j] is '[')
            {
                int start = j + 1;
                int endRel = span[start..].IndexOf(']');
                if (endRel < 0)
                {
                    bracketParsed[write++] = span[j++];
                    continue;
                }

                int end = start + endRel;
                int pipeRel = span.Slice(start, endRel).IndexOf('|');
                
                ReadOnlySpan<char> part = pipeRel >= 0 ? span[(start + pipeRel + 1)..end] : span[start..end];
                
                part.CopyTo(bracketParsed[write..]);

                write += part.Length;
                j = end + 1;
                continue;
            }
            bracketParsed[write++] = span[j++];
        }

        ReadOnlySpan<char> trimSpan = bracketParsed[..write];

        // 3. GLOBAL TRIM
        int startTrim = 0;
        int endTrim = trimSpan.Length - 1;

        while (startTrim <= endTrim && char.IsWhiteSpace(trimSpan[startTrim]))
            startTrim++;

        while (endTrim >= startTrim && char.IsWhiteSpace(trimSpan[endTrim]))
            endTrim--;

        ReadOnlySpan<char> finalSpan = startTrim > endTrim ?
            trimSpan : trimSpan.Slice(startTrim, endTrim - startTrim + 1);

        // 4. Remove bo/price 2 last lines
        int lastPos = finalSpan.LastIndexOf(Strings.ItemInfoDelimiter);
        if (lastPos >= 0)
        {
            ReadOnlySpan<char> lastLine = finalSpan[(lastPos + Strings.ItemInfoDelimiter.Length)..];
            
            if (lastLine.Contain(Strings.Word.bo) || lastLine.Contain(Strings.Word.price))
            {
                finalSpan = finalSpan[..lastPos];
            }
        }

        // 5. SPLIT FINAL
        int delimiterCount = finalSpan.Count(Strings.ItemInfoDelimiter);
        string[] result = new string[delimiterCount + 1];

        int index = 0;
        while (true)
        {
            int pos = finalSpan.IndexOf(Strings.ItemInfoDelimiter);
            ReadOnlySpan<char> part = pos >= 0 ? finalSpan[..pos] : finalSpan;

            // Filling result array
            result[index++] = part.ToString();

            if (pos < 0)
                break;

            finalSpan = finalSpan[(pos + Strings.ItemInfoDelimiter.Length)..];
        }

        if (rented is not null)
        {
            ArrayPool<char>.Shared.Return(rented, clearArray: true);
        }

        return result;
    }

    /// <summary>
    /// Returns the number of chars to skip if 'source' starts with one of the '/' separated variants.
    /// </summary>
    /// <param name="source">CRLF normalized text, starting at a line start</param>
    /// <param name="variants">'/' separated variants to match</param>
    /// <param name="withDelimiter">true to also skip the following CRLF + ItemInfoDelimiter + CRLF</param>
    /// <returns>Number of chars to skip, 0 if nothing matched</returns>
    private static int GetSkipLength(ReadOnlySpan<char> source, ReadOnlySpan<char> variants, bool withDelimiter)
    {
        foreach (Range r in variants.Split('/'))
        {
            ReadOnlySpan<char> variant = variants[r];
            if (variant.IsEmpty || !source.StartsWith(variant))
                continue;

            ReadOnlySpan<char> rest = source[variant.Length..];
            bool hasCrlf = rest.StartsWith(Strings.CRLF);

            if (!withDelimiter)
            {
                // skip the whole line : text + CRLF if present
                return hasCrlf ? variant.Length + Strings.CRLF.Length : variant.Length;
            }

            // expected after text : CRLF + ItemInfoDelimiter + CRLF
            if (hasCrlf)
            {
                rest = rest[Strings.CRLF.Length..];
                if (rest.StartsWith(Strings.ItemInfoDelimiter)
                    && rest[Strings.ItemInfoDelimiter.Length..].StartsWith(Strings.CRLF))
                {
                    return variant.Length + Strings.ItemInfoDelimiter.Length + 2 * Strings.CRLF.Length;
                }
            }
        }
        return 0;
    }
}
