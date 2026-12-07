using System.Collections.Concurrent;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;

namespace SanskritDictionaries;

/// <summary>
/// Abbreviation and literary-source tables of one dictionary, taken from
/// csl-pywork (the data behind the Cologne web display's tooltips) and
/// embedded into the binary as resources "Abbreviations/&lt;code&gt;ab.txt" and
/// "Abbreviations/&lt;code&gt;auth.txt".
/// </summary>
public sealed partial class AbbrTable
{
    readonly Dictionary<string, string> _ab = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _auth = new(StringComparer.Ordinal);
    int _authMaxLen;

    public string Code { get; }
    public IReadOnlyDictionary<string, string> Abbreviations => _ab;
    public IReadOnlyDictionary<string, string> Sources => _auth;
    public bool IsEmpty => _ab.Count == 0 && _auth.Count == 0;

    static readonly ConcurrentDictionary<string, AbbrTable> Cache = new();

    [GeneratedRegex("<disp>(.*?)</disp>", RegexOptions.Singleline)] private static partial Regex DispRe();
    [GeneratedRegex(@"^\d+:\d+\w*$")] private static partial Regex MwAuthIdRe();
    [GeneratedRegex(@"\s+")] private static partial Regex SpaceRe();
    [GeneratedRegex("<[^>]+>")] private static partial Regex TagRe();

    AbbrTable(string code) => Code = code;

    public static AbbrTable For(string code) => Cache.GetOrAdd(code, c =>
    {
        var t = new AbbrTable(c);
        if (ReadResource($"{c}ab.txt") is { } ab) t.LoadAbbreviations(ab);
        if (ReadResource($"{c}auth.txt") is { } auth) t.LoadSources(auth);
        return t;
    });

    /// <summary>A table parsed from the given texts (tests; same parsers as the embedded tables).</summary>
    internal static AbbrTable FromText(string code, string abbreviations, string sources)
    {
        var t = new AbbrTable(code);
        t.LoadAbbreviations(abbreviations);
        t.LoadSources(sources);
        return t;
    }

    /// <summary>Codes of the dictionaries that ship an abbreviation or source table.</summary>
    public static List<string> Available() =>
        Assembly.GetExecutingAssembly().GetManifestResourceNames()
            .Where(n => n.StartsWith("Abbreviations/"))
            .Select(n => Path.GetFileNameWithoutExtension(n))
            .Select(n => n.EndsWith("auth") ? n[..^4] : n.EndsWith("ab") ? n[..^2] : n)
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

    static string? ReadResource(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Abbreviations/" + name);
        if (s == null) return null;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    static string Clean(string s) =>
        SpaceRe().Replace(TagRe().Replace(WebUtility.HtmlDecode(s), ""), " ").Trim().TrimEnd('.').Trim();

    /// <summary>Lines: "key&lt;TAB&gt;&lt;id&gt;key&lt;/id&gt; &lt;disp&gt;expansion&lt;/disp&gt; …"; ';' starts a comment.</summary>
    internal void LoadAbbreviations(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            if (line.Length == 0 || line[0] == ';') continue;
            var tab = line.IndexOf('\t');
            if (tab <= 0) continue;
            var key = WebUtility.HtmlDecode(line[..tab]).Trim();
            var m = DispRe().Match(line);
            var exp = Clean(m.Success ? m.Groups[1].Value : line[(tab + 1)..]);
            if (key.Length == 0 || exp.Length == 0 || exp is "?" or "? - ?") continue;
            _ab.TryAdd(key, exp);
        }
    }

    /// <summary>Lines: "key&lt;TAB&gt;expansion", or (mw) "01:02&lt;TAB&gt;key&lt;TAB&gt;expansion&lt;TAB&gt;type".</summary>
    internal void LoadSources(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            if (line.Length == 0 || line[0] == ';') continue;
            var f = line.Split('\t');
            if (f.Length < 2) continue;
            int k = MwAuthIdRe().IsMatch(f[0]) && f.Length >= 3 ? 1 : 0;
            var key = WebUtility.HtmlDecode(f[k]).Trim();
            var exp = Clean(f[k + 1]);
            if (key.Length == 0 || exp.Length == 0) continue;
            if (_auth.TryAdd(key, exp)) _authMaxLen = Math.Max(_authMaxLen, key.Length);
        }
    }

    /// <summary>Expansion of a grammatical abbreviation (content of &lt;ab&gt; / &lt;lex&gt;):
    /// the whole text, else each space-separated part that is known
    /// ("m. f." → "masculine; feminine").</summary>
    public string? ExpandAbbreviation(string text)
    {
        text = text.Trim();
        if (text.Length == 0) return null;
        if (Lookup(_ab, text) is { } whole) return whole;
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return null;
        var exps = parts.Select(p => Lookup(_ab, p)).ToList();
        return exps.Any(e => e != null) ? string.Join("; ", exps.Select((e, i) => e ?? parts[i])) : null;
    }

    static string? Lookup(Dictionary<string, string> d, string key)
    {
        if (d.TryGetValue(key, out var v)) return v;
        if (key.EndsWith('.') && d.TryGetValue(key[..^1], out v)) return v;
        if (!key.EndsWith('.') && d.TryGetValue(key + ".", out v)) return v;
        return null;
    }

    /// <summary>Longest literary-source abbreviation that starts the text of an
    /// &lt;ls&gt; ("MBh. iii, 24" → ("MBh.", "Mahābhārata")), ending at a word boundary.</summary>
    public (string Key, string Expansion)? ExpandSource(string text)
    {
        text = text.Trim();
        for (int len = Math.Min(_authMaxLen, text.Length); len > 0; len--)
        {
            if (len < text.Length && !(text[len - 1] == '.' || text[len] is ' ' or ',' or '.' or ';')) continue;
            var key = text[..len];
            if (_auth.TryGetValue(key, out var exp)) return (key, exp);
        }
        return null;
    }
}
