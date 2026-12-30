using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Pawmarks.Core;

/// <summary>Reads the wiki's pages. Text from the wiki is only ever shown or read as numbers; anything odd is skipped.</summary>
public static partial class WikiParser
{
    public const string Site = "https://github.com/Em-Six/FFXIVWaymarkPresets/wiki/";

    private const float FarthestSensible = 5000f;
    private static readonly string[] MarkNames = ["A", "B", "C", "D", "One", "Two", "Three", "Four"];
    private static readonly JsonDocumentOptions Lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    // Page names contain brackets, such as "Abyssos-(Savage)".
    [GeneratedRegex(@"https://github\.com/Em-Six/FFXIVWaymarkPresets/wiki/((?:[^\s()\[\]<>""/?#]|\([^\s()/?#]*\))+)", RegexOptions.IgnoreCase)]
    private static partial Regex PageLink();

    [GeneratedRegex(@"!\[[^\]]*\]\(\s*(https://[^\s)]+)\s*\)|<img[^>]*\ssrc=""(https://[^""\s]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex Image();

    [GeneratedRegex(@"\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tag();

    /// <summary>The wiki pages this page links to, as they are named in the address.</summary>
    public static IReadOnlyList<string> Links(string markdown)
        => PageLink().Matches(markdown).Select(m => Uri.UnescapeDataString(m.Groups[1].Value)).Distinct().ToList();

    public static IReadOnlyList<MarkSet> Sets(string page, string markdown)
    {
        var found = new List<MarkSet>();
        string heading = string.Empty, sub = string.Empty;
        var notes = new List<string>();
        var code = new List<string>();
        var inCode = false;
        var wantsPicture = false;

        foreach (var line in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var text = line.Trim();
            if (text.StartsWith("```", StringComparison.Ordinal))
            {
                if (inCode && Read(string.Join('\n', code), Title(heading, sub), Notes(notes), page) is { } set)
                {
                    found.Add(set);
                    notes.Clear();
                    wantsPicture = true;
                }

                inCode = !inCode;
                code.Clear();
            }
            else if (inCode)
            {
                code.Add(line);
            }
            else if (text.StartsWith('#'))
            {
                var level = text.TakeWhile(c => c == '#').Count();
                var name = Plain(text[level..]);
                if (level <= 3)
                    (heading, sub) = (level < 3 ? string.Empty : name, string.Empty);
                else
                    sub = name;
                notes.Clear();
                wantsPicture = false;
            }
            else if (Image().Match(text) is { Success: true } image)
            {
                if (wantsPicture)
                    found[^1] = found[^1] with { Picture = image.Groups[1].Success ? image.Groups[1].Value : image.Groups[2].Value };
                wantsPicture = false;
            }
            else if (Plain(text) is { Length: > 0 } note)
            {
                notes.Add(note);
            }
        }

        return found;
    }

    private static string Title(string heading, string sub) => $"{heading} {sub}".Trim();

    private static string Notes(List<string> notes)
    {
        var text = string.Join('\n', notes);
        return text.Length > 1000 ? text[..1000] + "..." : text;
    }

    private static string Plain(string text)
    {
        text = Image().Replace(text, string.Empty);
        text = Link().Replace(text, "$1");
        return Tag().Replace(text, " ").Replace("**", string.Empty, StringComparison.Ordinal).Trim();
    }

    private static MarkSet? Read(string json, string title, string notes, string page)
    {
        try
        {
            using var doc = JsonDocument.Parse(json, Lenient);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("MapID", out var map) || !map.TryGetUInt16(out var duty) || duty == 0)
                return null;
            var marks = new Vector3?[MarkSet.Count];
            for (var i = 0; i < marks.Length; i++)
            {
                if (!root.TryGetProperty(MarkNames[i], out var mark) || !mark.TryGetProperty("Active", out var active) || !active.GetBoolean())
                    continue;
                var at = new Vector3(Number(mark, "X"), Number(mark, "Y"), Number(mark, "Z"));
                if (!(at.Length() < FarthestSensible))
                    return null;
                marks[i] = at;
            }

            if (MarkSet.Empty(marks))
                return null;
            var own = root.TryGetProperty("Name", out var name) ? name.GetString()?.Trim() ?? string.Empty : string.Empty;
            if (title.Length == 0)
                title = own.Length == 0 ? "Standard" : own;
            return new MarkSet(duty, title, notes, null, page, marks) { OwnName = own };
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or KeyNotFoundException)
        {
            return null;
        }
    }

    private static float Number(JsonElement mark, string axis) => mark.GetProperty(axis).GetSingle();
}
