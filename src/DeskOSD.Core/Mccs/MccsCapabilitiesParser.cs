using System.Globalization;

namespace DeskOSD.Core.Mccs;

public static class MccsCapabilitiesParser
{
    public static ParsedCapabilities Parse(string? raw)
    {
        var empty = new Dictionary<byte, IReadOnlyList<ushort>>();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new ParsedCapabilities(null, null, empty);
        }

        var model = ExtractSectionValue(raw, "model");
        var mccsVersion = ExtractSectionValue(raw, "mccs_ver");
        var vcpSection = ExtractSectionValue(raw, "vcp");

        if (string.IsNullOrWhiteSpace(vcpSection))
        {
            return new ParsedCapabilities(model, mccsVersion, empty);
        }

        var vcpCodes = ParseVcpBlock(vcpSection);
        return new ParsedCapabilities(model, mccsVersion, vcpCodes);
    }

    private static string? ExtractSectionValue(string raw, string sectionName)
    {
        var index = 0;
        while (index < raw.Length)
        {
            var found = raw.IndexOf(sectionName, index, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                return null;
            }

            var beforeOk = found == 0 || !char.IsLetterOrDigit(raw[found - 1]) && raw[found - 1] != '_';
            var afterIndex = found + sectionName.Length;
            while (afterIndex < raw.Length && char.IsWhiteSpace(raw[afterIndex]))
            {
                afterIndex++;
            }

            if (beforeOk && afterIndex < raw.Length && raw[afterIndex] == '(')
            {
                var contentStart = afterIndex + 1;
                var depth = 1;
                var cursor = contentStart;
                while (cursor < raw.Length && depth > 0)
                {
                    if (raw[cursor] == '(')
                    {
                        depth++;
                    }
                    else if (raw[cursor] == ')')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            break;
                        }
                    }

                    cursor++;
                }

                var value = raw[contentStart..cursor].Trim();
                return string.IsNullOrEmpty(value) ? null : value;
            }

            index = found + sectionName.Length;
        }

        return null;
    }

    private static Dictionary<byte, IReadOnlyList<ushort>> ParseVcpBlock(string vcpContent)
    {
        var result = new Dictionary<byte, IReadOnlyList<ushort>>();
        var i = 0;

        while (i < vcpContent.Length)
        {
            SkipWhitespace(vcpContent, ref i);
            if (i >= vcpContent.Length)
            {
                break;
            }

            if (vcpContent[i] == ')')
            {
                i++;
                continue;
            }

            var tokenStart = i;
            while (i < vcpContent.Length && !char.IsWhiteSpace(vcpContent[i]) && vcpContent[i] != '(' && vcpContent[i] != ')')
            {
                i++;
            }

            var token = vcpContent[tokenStart..i];
            if (!TryParseHexByte(token, out var code))
            {
                if (i < vcpContent.Length && vcpContent[i] == '(')
                {
                    SkipParenthesizedGroup(vcpContent, ref i);
                }
                continue;
            }

            SkipWhitespace(vcpContent, ref i);
            var values = new List<ushort>();
            if (i < vcpContent.Length && vcpContent[i] == '(')
            {
                i++; // consume '('
                var groupStart = i;
                var depth = 1;
                while (i < vcpContent.Length && depth > 0)
                {
                    if (vcpContent[i] == '(')
                    {
                        depth++;
                    }
                    else if (vcpContent[i] == ')')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            break;
                        }
                    }

                    i++;
                }

                var valuesSlice = vcpContent[groupStart..i];
                if (i < vcpContent.Length && vcpContent[i] == ')')
                {
                    i++; // consume ')'
                }

                ParseValueList(valuesSlice, values);
            }

            if (!result.TryGetValue(code, out var existing) || (existing.Count == 0 && values.Count > 0))
            {
                result[code] = values;
            }
        }

        return result;
    }

    private static void ParseValueList(string slice, List<ushort> values)
    {
        var seen = new HashSet<ushort>();
        var tokens = slice.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        foreach (var rawToken in tokens)
        {
            var cleaned = rawToken.Trim('(', ')');
            if (cleaned.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned[2..];
            }

            if (ushort.TryParse(cleaned, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value)
                && seen.Add(value))
            {
                values.Add(value);
            }
        }
    }

    private static bool TryParseHexByte(string token, out byte value)
    {
        var cleaned = token.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? token[2..] : token;
        return byte.TryParse(cleaned, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }

    private static void SkipWhitespace(string text, ref int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }
    }

    private static void SkipParenthesizedGroup(string text, ref int index)
    {
        var depth = 0;
        while (index < text.Length)
        {
            if (text[index] == '(')
            {
                depth++;
            }
            else if (text[index] == ')')
            {
                depth--;
                if (depth <= 0)
                {
                    index++;
                    return;
                }
            }

            index++;
        }
    }
}
