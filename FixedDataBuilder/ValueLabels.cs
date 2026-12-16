using System.Text.RegularExpressions;

namespace FixedDataBuilder;

// Labels are display metadata only. Never replace a stored value or its comment.
internal static class ValueLabels
{
    public static IEnumerable<KeyValuePair<string, string>> Entries(string? comment)
    {
        if (string.IsNullOrEmpty(comment) || !comment.Contains("val", StringComparison.OrdinalIgnoreCase)) yield break;
        foreach (Match match in Regex.Matches(comment, @"(?<![a-zA-Z0-9_])val\s*=\s*\{([^{}]*)\}",
                     RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            foreach (var entry in match.Groups[1].Value.Split(';'))
            {
                var colon = entry.IndexOf(':');
                if (colon <= 0) continue;
                var key = entry[..colon].Trim();
                var name = entry[(colon + 1)..].Trim();
                if (key.Length > 0 && name.Length > 0) yield return new(key, name);
            }
        }
    }

    public static string Description(string? comment, string value)
    {
        var key = value.Trim(' ', '\u3000');
        foreach (var pair in Entries(comment))
            if (pair.Key == key) return $"　名称: {pair.Value}";
        return "";
    }
}
