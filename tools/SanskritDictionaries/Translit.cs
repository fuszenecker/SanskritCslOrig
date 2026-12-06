using System.Text;
using System.Text.RegularExpressions;

namespace SanskritDictionaries;

/// <summary>
/// Transliteration between SLP1 (the storage encoding of csl-orig) and HK,
/// ITRANS, IAST and Devanagari. SLP1 is the pivot: input is decoded to SLP1,
/// output is encoded from SLP1. Roman decoders use greedy longest match, so
/// multi-letter tokens (kh, RRi, ai) win over their prefixes.
/// </summary>
public static partial class Translit
{
    public static readonly string[] Schemes = ["slp1", "hk", "itrans", "iast", "deva"];

    public const string Slp1Vowels = "aAiIuUfFxXeEoO";
    public const string Slp1Consonants = "kKgGNcCjJYwWqQRtTdDnpPbBmyrlvSzshL";
    const string Slp1Accents = "/\\^";

    // (token, slp1). The FIRST token for a given SLP1 value is used for output;
    // later ones are input aliases.
    static readonly (string, string)[] Hk =
    [
        ("a", "a"), ("A", "A"), ("i", "i"), ("I", "I"), ("u", "u"), ("U", "U"),
        ("R", "f"), ("RR", "F"), ("lR", "x"), ("lRR", "X"),
        ("e", "e"), ("ai", "E"), ("o", "o"), ("au", "O"),
        ("M", "M"), ("H", "H"), ("~", "~"), ("'", "'"),
        ("k", "k"), ("kh", "K"), ("g", "g"), ("gh", "G"), ("G", "N"),
        ("c", "c"), ("ch", "C"), ("j", "j"), ("jh", "J"), ("J", "Y"),
        ("T", "w"), ("Th", "W"), ("D", "q"), ("Dh", "Q"), ("N", "R"),
        ("t", "t"), ("th", "T"), ("d", "d"), ("dh", "D"), ("n", "n"),
        ("p", "p"), ("ph", "P"), ("b", "b"), ("bh", "B"), ("m", "m"),
        ("y", "y"), ("r", "r"), ("l", "l"), ("v", "v"),
        ("z", "S"), ("S", "z"), ("s", "s"), ("h", "h"), ("L", "L"),
    ];

    static readonly (string, string)[] Itrans =
    [
        ("a", "a"), ("A", "A"), ("aa", "A"), ("i", "i"), ("I", "I"), ("ii", "I"),
        ("u", "u"), ("U", "U"), ("uu", "U"),
        ("RRi", "f"), ("R^i", "f"), ("RRI", "F"), ("R^I", "F"),
        ("LLi", "x"), ("L^i", "x"), ("LLI", "X"), ("L^I", "X"),
        ("e", "e"), ("ai", "E"), ("o", "o"), ("au", "O"),
        ("M", "M"), (".m", "M"), (".n", "M"), ("H", "H"), (".N", "~"),
        (".a", "'"), ("'", "'"),
        ("k", "k"), ("kh", "K"), ("g", "g"), ("gh", "G"), ("~N", "N"), ("N^", "N"),
        ("ch", "c"), ("Ch", "C"), ("chh", "C"), ("j", "j"), ("jh", "J"),
        ("~n", "Y"), ("JN", "Y"),
        ("T", "w"), ("Th", "W"), ("D", "q"), ("Dh", "Q"), ("N", "R"),
        ("t", "t"), ("th", "T"), ("d", "d"), ("dh", "D"), ("n", "n"),
        ("p", "p"), ("ph", "P"), ("b", "b"), ("bh", "B"), ("m", "m"),
        ("y", "y"), ("r", "r"), ("l", "l"), ("v", "v"), ("w", "v"),
        ("sh", "S"), ("Sh", "z"), ("shh", "z"), ("s", "s"), ("h", "h"),
        ("L", "L"), ("ld", "L"),
        ("x", "kz"), ("kSh", "kz"), ("GY", "jY"), ("j~n", "jY"), ("dny", "jY"),
    ];

    static readonly (string, string)[] Iast =
    [
        ("a", "a"), ("ā", "A"), ("i", "i"), ("ī", "I"), ("u", "u"), ("ū", "U"),
        ("ṛ", "f"), ("ṝ", "F"), ("ḷ", "x"), ("ḹ", "X"),
        ("e", "e"), ("ai", "E"), ("o", "o"), ("au", "O"),
        ("ṃ", "M"), ("ṁ", "M"), ("ḥ", "H"), ("m̐", "~"), ("'", "'"), ("’", "'"),
        ("k", "k"), ("kh", "K"), ("g", "g"), ("gh", "G"), ("ṅ", "N"),
        ("c", "c"), ("ch", "C"), ("j", "j"), ("jh", "J"), ("ñ", "Y"),
        ("ṭ", "w"), ("ṭh", "W"), ("ḍ", "q"), ("ḍh", "Q"), ("ṇ", "R"),
        ("t", "t"), ("th", "T"), ("d", "d"), ("dh", "D"), ("n", "n"),
        ("p", "p"), ("ph", "P"), ("b", "b"), ("bh", "B"), ("m", "m"),
        ("y", "y"), ("r", "r"), ("l", "l"), ("v", "v"),
        ("ś", "S"), ("ṣ", "z"), ("s", "s"), ("h", "h"), ("ḻ", "L"),
    ];

    /// <summary>Separator written between two tokens that would otherwise merge
    /// on decoding (HK/ITRANS "kubera_upAdhyAya"); the decoder skips it.</summary>
    public const char Separator = '_';

    sealed class RomanScheme
    {
        readonly Dictionary<string, string> _decode = new(StringComparer.Ordinal);
        readonly Dictionary<char, string> _encode = new();
        readonly int _maxLen;
        readonly bool _diaeresis;

        /// <param name="diaeresis">IAST: mark vowel hiatus the traditional way (praüga)
        /// instead of with the separator.</param>
        public RomanScheme(IEnumerable<(string Tok, string Slp)> table, bool diaeresis = false)
        {
            foreach (var (tok, slp) in table)
            {
                _decode.TryAdd(tok, slp);
                if (slp.Length == 1) _encode.TryAdd(slp[0], tok);
            }
            _diaeresis = diaeresis;
            if (diaeresis)
            {
                _decode.TryAdd("ï", "i");
                _decode.TryAdd("ü", "u");
            }
            _decode.TryAdd(Separator.ToString(), "");
            _maxLen = _decode.Keys.Max(k => k.Length);
        }

        public string Decode(string text)
        {
            var sb = new StringBuilder(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                bool hit = false;
                for (int size = Math.Min(_maxLen, text.Length - i); size > 0; size--)
                {
                    if (_decode.TryGetValue(text.Substring(i, size), out var slp))
                    {
                        sb.Append(slp);
                        i += size;
                        hit = true;
                        break;
                    }
                }
                if (!hit) sb.Append(text[i++]);
            }
            return sb.ToString();
        }

        /// <summary>Encode SLP1, keeping the result decodable: when two adjacent
        /// tokens would be read back as one (a+u → "au", k+h → "kh", ITRANS a+a →
        /// "aa"), a separator (or, in IAST, a diaeresis: aü, aï) is inserted.</summary>
        public string Encode(string slp1)
        {
            var sb = new StringBuilder(slp1.Length + 8);
            string? prevTok = null;
            char prev = '\0';
            foreach (var c in slp1)
            {
                if (!_encode.TryGetValue(c, out var tok))
                {
                    sb.Append(c);
                    prevTok = null;
                    continue;
                }
                if (prevTok != null && Decode(prevTok + tok) != $"{prev}{c}")
                {
                    if (_diaeresis && prev == 'a' && c is 'i' or 'u') tok = c == 'i' ? "ï" : "ü";
                    else sb.Append(Separator);
                }
                sb.Append(tok);
                prevTok = tok;
                prev = c;
            }
            return sb.ToString();
        }
    }

    static readonly Dictionary<string, RomanScheme> Roman = new()
    {
        ["hk"] = new(Hk),
        ["itrans"] = new(Itrans),
        ["iast"] = new(Iast, diaeresis: true),
        ["slp1"] = new((Slp1Vowels + Slp1Consonants + "MH~'").Select(c => (c.ToString(), c.ToString()))),
    };

    // --- Devanagari -------------------------------------------------------

    static readonly Dictionary<char, char> DevaVowel = Zip("aAiIuUfFxXeEoO", "अआइईउऊऋॠऌॡएऐओऔ");
    static readonly Dictionary<char, char> DevaMatra = Zip("AiIuUfFxXeEoO", "ािीुूृॄॢॣेैोौ");
    static readonly Dictionary<char, char> DevaCons = Zip(Slp1Consonants, "कखगघङचछजझञटठडढणतथदधनपफबभमयरलवशषसहळ");
    static readonly Dictionary<char, char> DevaOther = Zip("MH~'", "ंःँऽ");
    const char Virama = '्';
    static readonly Dictionary<char, char> RevVowel = Rev(DevaVowel), RevMatra = Rev(DevaMatra),
        RevCons = Rev(DevaCons), RevOther = Rev(DevaOther);

    static Dictionary<char, char> Zip(string a, string b) => a.Zip(b).ToDictionary(p => p.First, p => p.Second);
    static Dictionary<char, char> Rev(Dictionary<char, char> d) => d.ToDictionary(p => p.Value, p => p.Key);

    static string Slp1ToDeva(string s)
    {
        var sb = new StringBuilder(s.Length * 2);
        for (int i = 0; i < s.Length;)
        {
            char c = s[i];
            if (DevaCons.TryGetValue(c, out var cons))
            {
                sb.Append(cons);
                char nxt = i + 1 < s.Length ? s[i + 1] : '\0';
                if (nxt == 'a') i += 2;
                else if (DevaMatra.TryGetValue(nxt, out var m)) { sb.Append(m); i += 2; }
                else { sb.Append(Virama); i++; }
                continue;
            }
            if (DevaVowel.TryGetValue(c, out var v)) sb.Append(v);
            else if (DevaOther.TryGetValue(c, out var o)) sb.Append(o);
            else if (c == '.' && i + 1 < s.Length && s[i + 1] == '.') { sb.Append('॥'); i += 2; continue; }
            else if (c == '.') sb.Append('।');
            else sb.Append(c);
            i++;
        }
        return sb.ToString();
    }

    static string DevaToSlp1(string s)
    {
        s = s.Replace("़", ""); // nukta: no SLP1 equivalent
        var sb = new StringBuilder(s.Length * 2);
        for (int i = 0; i < s.Length;)
        {
            char c = s[i];
            if (RevCons.TryGetValue(c, out var cons))
            {
                sb.Append(cons);
                char nxt = i + 1 < s.Length ? s[i + 1] : '\0';
                if (nxt == Virama) i += 2;
                else if (RevMatra.TryGetValue(nxt, out var m)) { sb.Append(m); i += 2; }
                else { sb.Append('a'); i++; }
                continue;
            }
            if (RevVowel.TryGetValue(c, out var v)) sb.Append(v);
            else if (RevOther.TryGetValue(c, out var o)) sb.Append(o);
            else if (c >= '०' && c <= '९') sb.Append((char)('0' + (c - '०')));
            else if (c == '॥') sb.Append("..");
            else if (c == '।') sb.Append('.');
            else sb.Append(c);
            i++;
        }
        return sb.ToString();
    }

    // --- Public API -------------------------------------------------------

    public static string ToSlp1(string text, string scheme)
    {
        scheme = scheme.ToLowerInvariant();
        if (scheme == "deva") return DevaToSlp1(text);
        if (scheme == "iast") text = text.Normalize(NormalizationForm.FormC).ToLowerInvariant();
        return Roman[scheme].Decode(text);
    }

    public static string FromSlp1(string slp1, string scheme)
    {
        scheme = scheme.ToLowerInvariant();
        return scheme switch
        {
            "slp1" => slp1,
            "deva" => Slp1ToDeva(slp1),
            "iast" => Roman["iast"].Encode(slp1).Normalize(NormalizationForm.FormC),
            _ => Roman[scheme].Encode(slp1),
        };
    }

    public static string Transliterate(string text, string src, string dst) => FromSlp1(ToSlp1(text, src), dst);

    [GeneratedRegex("[ऀ-ॿ]")] private static partial Regex DevaRe();
    [GeneratedRegex("[āīūṛṝḷḹṃṁḥṅñṭḍṇśṣïüĀĪŪṚṜḶṂḤṄÑṬḌṆŚṢ]")] private static partial Regex IastRe();

    /// <summary>Override the configured input scheme only when the query is
    /// unambiguously Devanagari or IAST (non-ASCII letters).</summary>
    public static string DetectScheme(string text, string fallback)
    {
        if (DevaRe().IsMatch(text)) return "deva";
        if (IastRe().IsMatch(text.Normalize(NormalizationForm.FormC))) return "iast";
        return fallback;
    }

    public static string StripAccents(string slp1)
    {
        if (slp1.IndexOfAny(Slp1Accents.ToCharArray()) < 0) return slp1;
        var sb = new StringBuilder(slp1.Length);
        foreach (var c in slp1) if (Slp1Accents.IndexOf(c) < 0) sb.Append(c);
        return sb.ToString();
    }

    // --- Search keys ------------------------------------------------------

    [GeneratedRegex("[NYRnm](?=[kKgGcCjJwWqQtTdDpPbB])")] private static partial Regex NasalBeforeStop();
    [GeneratedRegex("[^aAiIuUfFxXeEoOkKgGNcCjJYwWqQRtTdDnpPbBmyrlvSzshLMH~]")] private static partial Regex NotSlp1();

    /// <summary>Spelling-variant-tolerant key: letters only, homorganic nasal
    /// before a stop written as anusvara (akampana == akaMpana), final visarga
    /// dropped (Sabdakalpadruma-style nominatives: devaH == deva).</summary>
    public static string NormKey(string slp1)
    {
        var s = NotSlp1().Replace(slp1, "");
        s = NasalBeforeStop().Replace(s, "M");
        if (s.Length > 1 && s[^1] == 'H') s = s[..^1];
        return s;
    }

    static readonly Dictionary<char, string> LooseMap = new()
    {
        ['A'] = "a", ['I'] = "i", ['U'] = "u", ['f'] = "r", ['F'] = "r", ['x'] = "l", ['X'] = "l",
        ['E'] = "ai", ['O'] = "au",
        ['K'] = "k", ['G'] = "g", ['N'] = "n", ['C'] = "c", ['J'] = "j", ['Y'] = "n",
        ['w'] = "t", ['W'] = "t", ['q'] = "d", ['Q'] = "d", ['R'] = "n",
        ['T'] = "t", ['D'] = "d", ['P'] = "p", ['B'] = "b",
        ['S'] = "s", ['z'] = "s", ['M'] = "m", ['H'] = "", ['~'] = "", ['L'] = "l",
    };

    /// <summary>Phonetic skeleton used for suggestions: ignores vowel length,
    /// aspiration, retroflexion, sibilant and nasal distinctions.</summary>
    public static string LooseKey(string slp1)
    {
        var sb = new StringBuilder();
        foreach (var c in NormKey(slp1))
            if (LooseMap.TryGetValue(c, out var r)) sb.Append(r); else sb.Append(c);
        return sb.ToString();
    }
}
