using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DeskOSD.Core.Mccs;

public sealed class MonitorProfileDatabase
{
    private const string EmbeddedResourceName = "DeskOSD.Core.Data.monitor-profiles.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly Lazy<MonitorProfileDatabase> LazyDefault = new(() => LoadDefault(GetDefaultUserOverridePath()));

    private readonly List<ParsedProfile> _profiles;

    public static MonitorProfileDatabase Default => LazyDefault.Value;

    private MonitorProfileDatabase(List<ParsedProfile> profiles)
    {
        _profiles = profiles;
    }

    public static string GetDefaultUserOverridePath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "DeskOSD", "monitor-profiles.json");
    }

    public static MonitorProfileDatabase LoadDefault(string? userOverridePath)
    {
        var list = new List<ParsedProfile>();

        // Load embedded built-in database first (priority 0)
        var embeddedJson = ReadEmbeddedJson();
        if (!string.IsNullOrWhiteSpace(embeddedJson))
        {
            list.AddRange(ParseProfiles(embeddedJson, isUserOverride: false));
        }

        // Load optional user override database (priority 1, wins over embedded)
        if (!string.IsNullOrWhiteSpace(userOverridePath) && File.Exists(userOverridePath))
        {
            try
            {
                var userJson = File.ReadAllText(userOverridePath);
                list.AddRange(ParseProfiles(userJson, isUserOverride: true));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Ignore corrupt or unreadable user profile override and keep built-in database
            }
        }

        return new MonitorProfileDatabase(list);
    }

    public static MonitorProfileDatabase FromJson(string json)
    {
        var parsed = ParseProfiles(json, isUserOverride: false);
        return new MonitorProfileDatabase(parsed);
    }

    public bool TryResolveOptionLabel(
        string? modelName,
        string? friendlyName,
        byte vcpCode,
        ushort value,
        out string label)
    {
        label = string.Empty;
        if (_profiles.Count == 0)
        {
            return false;
        }

        ParsedProfile? bestProfile = null;
        var bestScore = -1;

        foreach (var profile in _profiles)
        {
            if (!profile.VcpOptions.TryGetValue(vcpCode, out var values) || !values.ContainsKey(value))
            {
                continue;
            }

            var matchLen = GetBestMatchLength(profile.MatchPatterns, modelName, friendlyName);
            if (matchLen <= 0)
            {
                continue;
            }

            // User override takes precedence; within the same tier, longest/most specific match wins
            var score = (profile.IsUserOverride ? 10000 : 0) + matchLen;
            if (score > bestScore)
            {
                bestScore = score;
                bestProfile = profile;
            }
        }

        if (bestProfile is not null && bestProfile.VcpOptions[vcpCode].TryGetValue(value, out var resolved))
        {
            label = resolved;
            return true;
        }

        return false;
    }

    private static int GetBestMatchLength(IReadOnlyList<string> patterns, string? modelName, string? friendlyName)
    {
        var best = 0;
        foreach (var pattern in patterns)
        {
            if (string.IsNullOrWhiteSpace(pattern))
            {
                continue;
            }

            var matched = (!string.IsNullOrWhiteSpace(modelName)
                           && modelName.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                          || (!string.IsNullOrWhiteSpace(friendlyName)
                              && friendlyName.Contains(pattern, StringComparison.OrdinalIgnoreCase));

            if (matched && pattern.Length > best)
            {
                best = pattern.Length;
            }
        }

        return best;
    }

    private static string? ReadEmbeddedJson()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static List<ParsedProfile> ParseProfiles(string json, bool isUserOverride)
    {
        var result = new List<ParsedProfile>();
        ProfileFileDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<ProfileFileDto>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return result;
        }

        if (dto?.Profiles is null)
        {
            return result;
        }

        foreach (var entry in dto.Profiles)
        {
            if (entry.Match is null || entry.Match.Count == 0 || entry.VcpOptions is null)
            {
                continue;
            }

            var vcpMap = new Dictionary<byte, Dictionary<ushort, string>>();
            foreach (var (rawCode, rawValues) in entry.VcpOptions)
            {
                if (!TryParseHexByte(rawCode, out var code) || rawValues is null)
                {
                    continue;
                }

                var valueMap = new Dictionary<ushort, string>();
                foreach (var (rawVal, label) in rawValues)
                {
                    if (TryParseHexUShort(rawVal, out var val) && !string.IsNullOrWhiteSpace(label))
                    {
                        valueMap[val] = label.Trim();
                    }
                }

                if (valueMap.Count > 0)
                {
                    vcpMap[code] = valueMap;
                }
            }

            if (vcpMap.Count > 0)
            {
                result.Add(new ParsedProfile(entry.Name ?? string.Empty, entry.Match, vcpMap, isUserOverride));
            }
        }

        return result;
    }

    private static bool TryParseHexByte(string input, out byte value)
    {
        var cleaned = input.Trim();
        if (cleaned.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned[2..];
        }

        return byte.TryParse(cleaned, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseHexUShort(string input, out ushort value)
    {
        var cleaned = input.Trim();
        if (cleaned.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned[2..];
        }

        return ushort.TryParse(cleaned, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }

    private sealed record ParsedProfile(
        string Name,
        IReadOnlyList<string> MatchPatterns,
        Dictionary<byte, Dictionary<ushort, string>> VcpOptions,
        bool IsUserOverride);

    private sealed class ProfileFileDto
    {
        [JsonPropertyName("profiles")]
        public List<ProfileEntryDto>? Profiles { get; set; }
    }

    private sealed class ProfileEntryDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("match")]
        public List<string>? Match { get; set; }

        [JsonPropertyName("vcpOptions")]
        public Dictionary<string, Dictionary<string, string>>? VcpOptions { get; set; }
    }
}
