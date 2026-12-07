using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SanskritDictionaries;

/// <summary>
/// Turns a raw csl-orig record body (Cologne markup) into terminal text.
/// Pipeline: apply inline corrections {{old->new||…}} → drop metadata
/// (&lt;info/&gt;, {part=…}, ';' comment lines) → join print lines (re-joining
/// words hyphenated at a line end) → tokenise markup, transliterating SLP1
/// runs and mapping markup to ANSI styles → word-wrap by visible width.
/// </summary>
public sealed partial class Renderer(string output, bool color, int width, bool expand = false)
{
    public string Output { get; } = output;
    public bool Color { get; } = color;
    public int Width { get; } = width;
    /// <summary>Append ⟨expansions⟩ after abbreviations and literary sources (--expand).</summary>
    public bool Expand { get; } = expand;

    const string Reset = "\x1b[0m";
    // 256-colour palette tuned for a dark (black) terminal background: no
    // "dim" attribute (unreadable on black), light tints instead of base colours.
    static readonly Dictionary<string, string> Styles = new()
    {
        ["skt"] = "\x1b[38;5;222m",     // Sanskrit (transliterated) – light gold
        ["bold"] = "\x1b[1;97m",        // bold bright white
        ["ital"] = "\x1b[3;38;5;189m",  // italic lavender (glosses, {%..%})
        ["ls"] = "\x1b[38;5;80m",       // literary source – teal
        ["lex"] = "\x1b[38;5;114m",     // grammatical category – light green
        ["ab"] = "\x1b[38;5;248m",      // abbreviation – light grey
        ["hom"] = "\x1b[1;38;5;213m",   // homonym number – bold pink
        ["note"] = "\x1b[38;5;246m",
        ["head"] = "\x1b[1;38;5;214m",  // headword line – bold orange
        ["dict"] = "\x1b[1;38;5;75m",   // dictionary title – bold sky blue
        ["meta"] = "\x1b[38;5;244m",    // L number, page, counts – grey
        ["exp"] = "\x1b[3;38;5;109m",   // ⟨expanded abbreviation⟩ – italic muted teal
    };

    // tag name -> style key (null: keep content, no style)
    static readonly Dictionary<string, string?> TagStyle = new()
    {
        ["s"] = "skt", ["i"] = "ital", ["b"] = "bold", ["ls"] = "ls", ["lex"] = "lex", ["vlex"] = "lex",
        ["ab"] = "ab", ["sab"] = "ab", ["hom"] = "hom", ["lang"] = "ital", ["etym"] = "ital",
        ["gk"] = "ital", ["bot"] = "ital", ["zoo"] = "ital", ["F"] = "note", ["note"] = "note", ["x"] = "exp",
    };
    static readonly HashSet<string> BlockTags = ["div", "P", "H", "HI", "HI1", "br", "C1", "C2", "C3", "C4", "C5"];

    // {{old->new||date|who|url|note}}; innermost first (no nested "{{"), applied until stable.
    [GeneratedRegex(@"\{\{((?:(?!\}\}|\{\{).)*?)->((?:(?!\}\}|\{\{).)*?)(?:\|(?:(?!\}\}|\{\{).)*)?\}\}", RegexOptions.Singleline)]
    private static partial Regex CorrectionRe();
    // Unterminated correction with metadata (lrv: "{{old->new||date|who|url|#}"): keep "new".
    [GeneratedRegex(@"\{\{((?:(?!\{\{|\}\}).)*?)->([^|\n]*?)\|\|[^¦\n]*?(?=[#%@]\}|¦|\n|$)")]
    private static partial Regex OpenCorrectionMetaRe();
    // Unterminated bare correction (pw: "{{old->new …" closed by nothing): drop "{{old->".
    [GeneratedRegex(@"\{\{(?:(?!\{\{|\}\}).)*?->")] private static partial Regex OpenCorrectionRe();
    // Alternate headword. Canonical {{Lbody=N}}; the data also has {{Lbody-N}}, {{Lbody=N}
    // and bare {{N}} (ap), all meaning the same.
    [GeneratedRegex(@"\{\{\s*(?:Lbody\s*[=-]\s*)?([0-9][0-9.]*)\s*\}\}?")] public static partial Regex LBodyRe();
    [GeneratedRegex(@"\{part=[^}]*\}")] private static partial Regex PartRe();
    [GeneratedRegex(@"<(?:info|lbinfo|pb|pc|vn|listinfo|symbol)\b(?:""[^""]*""|[^>""])*/?>|</vn>|<eid>[^<]*")] private static partial Regex DropRe();
    [GeneratedRegex(@"<[^<>]+>|\{[#%@]|[#%@]\}|¦|[ⒶⒷⒸⒹⓃⓇⓉⓈⓊⓋⓌⓍⓎⓏ]|\n")] private static partial Regex TokenRe();
    [GeneratedRegex(@"\x1b\[[0-9;]*m")] private static partial Regex AnsiRe();
    [GeneratedRegex(@"<(ab|lex|ls)\b([^>]*)>(.*?)</\1>", RegexOptions.Singleline)] private static partial Regex AbbrElementRe();
    [GeneratedRegex(@"\bn=""([^""]*)""")] private static partial Regex NAttrRe();
    [GeneratedRegex("<[^>]+>|\\{[#%@]|[#%@]\\}")] private static partial Regex MarkupRe();

    /// <summary>Insert "&lt;x&gt;⟨expansion⟩&lt;/x&gt;" after every &lt;ab&gt;, &lt;lex&gt; and &lt;ls&gt;
    /// element the dictionary's table (or an inline n="…" attribute) can expand.</summary>
    public static string ExpandAbbreviations(string text, AbbrTable table) =>
        AbbrElementRe().Replace(text, m =>
        {
            var name = m.Groups[1].Value;
            var n = NAttrRe().Match(m.Groups[2].Value) is { Success: true } na ? na.Groups[1].Value : null;
            var content = MarkupRe().Replace(m.Groups[3].Value, "").Trim();
            string? exp = name switch
            {
                // <ab n="Madalekha">M.</ab>: the expansion is given inline
                "ab" when n != null && n != content => n,
                "ab" or "lex" => table.ExpandAbbreviation(content),
                // <ls n="Ms.">6.</ls>: n names the (implied) source
                _ => table.ExpandSource(n ?? content)?.Expansion,
            };
            if (string.IsNullOrWhiteSpace(exp)) return m.Value;
            exp = exp.Replace('<', '‹').Replace('>', '›').Replace("{", "(").Replace("}", ")");
            return $"{m.Value} <x>⟨{exp}⟩</x>";
        });

    public string Style(string key, string text) => Color ? Styles[key] + text + Reset : text;

    /// <summary>Transliterate an SLP1 run to the output scheme (accents removed).</summary>
    public string Skt(string slp1) => Translit.FromSlp1(Translit.StripAccents(slp1), Output);

    public string Headword(string code, string k1, string k2)
    {
        var k = k2.Length > 0 ? k2 : k1;
        return Dicts.EnglishHeadwords.Contains(code) ? k : Skt(k).Replace('—', '-');
    }

    public static string Preprocess(string body)
    {
        for (string prev = ""; prev != body;)
        {
            prev = body;
            body = CorrectionRe().Replace(body, m => m.Groups[2].Value);
        }
        body = OpenCorrectionMetaRe().Replace(body, m => m.Groups[2].Value);
        body = OpenCorrectionRe().Replace(body, "");
        body = PartRe().Replace(body, "");
        body = LBodyRe().Replace(body, "");   // normally resolved by the caller; never show it raw
        body = DropRe().Replace(body, "");
        body = body.Replace("\U0001F784", "");  // 🞄 print-layout marker (md)
        var sb = new StringBuilder();
        foreach (var rawLine in body.Split('\n'))
        {
            var ln = rawLine.Trim();
            if (ln.Length == 0 || ln.StartsWith(';') || ln.StartsWith("[Page")) continue;
            if (sb.Length == 0) sb.Append(ln);
            else if (sb[^1] == '-' && !(sb.Length > 1 && sb[^2] == '-') && char.IsLetter(ln[0]))
            {
                sb.Length--;          // word broken across a print line
                sb.Append(ln);
            }
            else sb.Append(' ').Append(ln);
        }
        return sb.ToString();
    }

    public string Body(string code, string raw)
    {
        var text = Preprocess(raw);
        if (Expand) text = ExpandAbbreviations(text, AbbrTable.For(code));
        bool whole = Dicts.WholeBodySanskrit.Contains(code);
        var stack = new List<string>();
        int sktDepth = 0;
        var o = new StringBuilder();
        bool head = text.Contains('¦');   // text before ¦ is the headword part

        void Push(string key)
        {
            stack.Add(key);
            if (Color) o.Append(Styles[key]);
        }
        void Pop(string key)
        {
            int i = stack.LastIndexOf(key);
            if (i < 0) return;
            stack.RemoveAt(i);
            if (Color)
            {
                o.Append(Reset);
                foreach (var k in stack) o.Append(Styles[k]);
            }
        }
        void Text(string seg) => o.Append(sktDepth > 0 || whole ? Skt(seg) : seg);

        if (head) Push("bold");
        int pos = 0;
        foreach (Match m in TokenRe().Matches(text))
        {
            if (m.Index > pos) Text(text[pos..m.Index]);
            pos = m.Index + m.Length;
            var tok = m.Value;
            switch (tok)
            {
                case "{#": sktDepth++; Push("skt"); break;
                case "#}": sktDepth = Math.Max(0, sktDepth - 1); Pop("skt"); break;
                case "{%": Push("ital"); break;
                case "%}": Pop("ital"); break;
                case "{@": Push("bold"); break;
                case "@}": Pop("bold"); break;
                case "¦":
                    if (head) { Pop("bold"); head = false; }
                    if (pos < text.Length && text[pos] is not (',' or '.' or ';' or ':')) o.Append(' ');
                    break;
                case "Ⓑ" or "Ⓝ" or "\n": o.Append('\n'); break;
                default:
                    if (tok.Length == 1) o.Append(' ');   // other circled markers (ae)
                    else Tag(tok, o, Push, Pop, ref sktDepth);
                    break;
            }
        }
        if (pos < text.Length) Text(text[pos..]);
        if (Color) o.Append(Reset);
        return Wrap(o.ToString());
    }

    static void Tag(string tok, StringBuilder o, Action<string> push, Action<string> pop, ref int sktDepth)
    {
        bool closing = tok.StartsWith("</");
        bool selfClose = tok.EndsWith("/>");
        var inner = closing ? tok[2..^1] : tok[1..^1].TrimEnd('/');
        var name = inner.Split(' ', 2)[0];
        if (BlockTags.Contains(name))
        {
            if (!closing) o.Append('\n');
            return;
        }
        if (selfClose || !TagStyle.TryGetValue(name, out var key) || key == null) return;
        if (name == "s") sktDepth = Math.Max(0, sktDepth + (closing ? -1 : 1));
        if (closing) pop(key); else push(key);
    }

    public string Wrap(string text, string indent = "    ")
    {
        int w = Math.Max(20, Width - indent.Length);
        var paras = new List<string>();
        foreach (var para in text.Split('\n'))
        {
            var words = para.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) continue;
            var lines = new List<string>();
            var cur = new List<string>();
            int curLen = 0;
            foreach (var word in words)
            {
                int wl = VisibleLength(word);
                if (cur.Count > 0 && curLen + 1 + wl > w)
                {
                    lines.Add(string.Join(' ', cur));
                    cur = [word];
                    curLen = wl;
                }
                else
                {
                    curLen += wl + (cur.Count > 0 ? 1 : 0);
                    cur.Add(word);
                }
            }
            if (cur.Count > 0) lines.Add(string.Join(' ', cur));
            paras.Add(string.Join('\n', lines.Select(l => indent + l)));
        }
        return string.Join('\n', paras);
    }

    public static int VisibleLength(string s)
    {
        int n = 0;
        foreach (var ch in AnsiRe().Replace(s, ""))
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format))
                n++;
        }
        return n;
    }
}
