namespace SanskritDictionaries;

/// <summary>Static knowledge about the csl-orig dictionaries, derived from
/// inspecting v02/&lt;code&gt;/&lt;code&gt;.txt. A dictionary present on disk
/// but missing here still works with the default (markup-only) rendering.</summary>
public static class Dicts
{
    public static readonly IReadOnlyDictionary<string, string> Titles = new Dictionary<string, string>
    {
        ["abch"] = "Abhidhānacintāmaṇi (Hemacandra)",
        ["acc"] = "Aufrecht's Catalogus Catalogorum",
        ["acph"] = "Abhidhānacintāmaṇipariśiṣṭa",
        ["acsj"] = "Abhidhānacintāmaṇiśiloñcha",
        ["ae"] = "Apte's Student's English-Sanskrit Dictionary",
        ["ap"] = "Apte's Practical Sanskrit-English Dictionary (rev. ed.)",
        ["ap90"] = "Apte's Practical Sanskrit-English Dictionary (1890)",
        ["armh"] = "Halāyudhakośa (Abhidhānaratnamālā)",
        ["ben"] = "Benfey's Sanskrit-English Dictionary",
        ["bhs"] = "Edgerton's Buddhist Hybrid Sanskrit Dictionary",
        ["bop"] = "Bopp's Glossarium Sanscritum",
        ["bor"] = "Borooah's English-Sanskrit Dictionary",
        ["bur"] = "Burnouf's Dictionnaire classique sanscrit-français",
        ["cae"] = "Cappeller's Sanskrit-English Dictionary",
        ["ccs"] = "Cappeller's Sanskrit-Wörterbuch",
        ["fri"] = "Friš's Sanskrit-Czech-Russian-English glossary",
        ["gra"] = "Grassmann's Wörterbuch zum Rig-Veda",
        ["gst"] = "Goldstücker's Sanskrit-English Dictionary",
        ["ieg"] = "Sircar's Indian Epigraphical Glossary",
        ["inm"] = "Sörensen's Index to the Names in the Mahābhārata",
        ["krm"] = "Ramasubba Sastri's Kṛdantarūpamālā",
        ["lan"] = "Lanman's Sanskrit Reader vocabulary",
        ["lrv"] = "Vaidya's Standard Sanskrit-English Dictionary",
        ["mci"] = "Mehendale's Mahābhārata Cultural Index",
        ["md"] = "Macdonell's Sanskrit-English Dictionary",
        ["mw"] = "Monier-Williams Sanskrit-English Dictionary (1899)",
        ["mw72"] = "Monier-Williams Sanskrit-English Dictionary (1872)",
        ["mwe"] = "Monier-Williams English-Sanskrit Dictionary",
        ["nmmb"] = "Nāmamālikā",
        ["nybj"] = "Nyāyakośa",
        ["pe"] = "Vettam Mani's Purāṇic Encyclopaedia",
        ["pgn"] = "Personal and geographical names in the Gupta inscriptions",
        ["pui"] = "Dikshitar's Purāṇa Index",
        ["pw"] = "Böhtlingk's Sanskrit-Wörterbuch in kürzerer Fassung",
        ["pwg"] = "Böhtlingk & Roth's Sanskrit-Wörterbuch",
        ["pwkvn"] = "Böhtlingk's kürzere Fassung: Nachträge und Verbesserungen",
        ["sch"] = "Schmidt's Nachträge zum Sanskrit-Wörterbuch",
        ["shs"] = "Śabdasāgara (Jīvānanda Vidyāsāgara)",
        ["skd"] = "Śabdakalpadruma (Rādhākāntadeva)",
        ["snp"] = "Meulenbeld's Sanskrit names of plants",
        ["stc"] = "Stchoupak's Dictionnaire sanskrit-français",
        ["vcp"] = "Vācaspatya (Tārānātha Tarkavācaspati)",
        ["vei"] = "Macdonell & Keith's Vedic Index",
        ["wil"] = "Wilson's Sanskrit-English Dictionary",
        ["yat"] = "Yates's Sanskrit-English Dictionary",
    };

    /// <summary>Display order for dicts = "all": general Sanskrit-X dictionaries
    /// first, specialised indexes last; unknown codes appended alphabetically.</summary>
    public static readonly string[] Priority =
    [
        "mw", "ap90", "ap", "pw", "pwg", "cae", "md", "ben", "wil", "yat", "gst",
        "shs", "ccs", "sch", "pwkvn", "mw72", "lrv", "bhs", "gra", "lan", "bur",
        "stc", "bop", "skd", "vcp", "ieg", "inm", "mci", "pe", "pui", "vei",
        "pgn", "snp", "krm", "fri", "acc", "armh", "nybj", "abch", "acph",
        "acsj", "nmmb", "ae", "mwe", "bor",
    ];

    /// <summary>k1 is an English word, matched against the raw lower-cased query.</summary>
    public static readonly HashSet<string> EnglishHeadwords = ["ae", "mwe", "bor"];

    /// <summary>Whole body is SLP1 without {#..#}/&lt;s&gt; spans: every text run
    /// outside markup is transliterated.</summary>
    public static readonly HashSet<string> WholeBodySanskrit = ["skd", "vcp", "armh", "nybj", "nmmb"];

    /// <summary>Koshas without &lt;k1&gt;: each word of &lt;syns&gt;a-puM,b-strI is a key.</summary>
    public static readonly HashSet<string> SynonymLexicons = ["abch", "acph", "acsj", "nmmb"];

    public static string Title(string code) => Titles.TryGetValue(code, out var t) ? t : code;

    public static List<string> Order(IEnumerable<string> codes)
    {
        var rank = Priority.Select((c, i) => (c, i)).ToDictionary(p => p.c, p => p.i);
        return codes.Distinct()
            .OrderBy(c => rank.TryGetValue(c, out var r) ? r : rank.Count)
            .ThenBy(c => c, StringComparer.Ordinal)
            .ToList();
    }
}
