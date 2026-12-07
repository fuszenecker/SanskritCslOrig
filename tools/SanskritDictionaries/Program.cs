using System.Diagnostics;
using System.Text;

namespace SanskritDictionaries;

public static class Program
{
    static readonly string Version =
        (typeof(Program).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .FirstOrDefault() as System.Reflection.AssemblyInformationalVersionAttribute)
        ?.InformationalVersion.Split('+')[0] ?? "0.0.0";
    static readonly string[] Commands = ["search", "index", "dicts", "config", "translit", "abbr", "help"];

    const string Usage = """
        ds — offline lookup in the Cologne Digital Sanskrit Dictionaries (csl-orig v02)

        Usage:
          ds [search] WORD... [options]   look up a headword (* ? [..] = wildcards, lists headwords)
          ds index [--rebuild]            build / refresh the headword index
          ds dicts                        list dictionaries
          ds config [--init]              show effective configuration / write a template
          ds translit TEXT... -i X -o Y   transliterate text
          ds abbr DICT [ABBR...]          explain abbreviations / literary sources of a dictionary

        Options:
          -i, --input SCHEME     scheme of the query: slp1 hk itrans iast deva
          -o, --output SCHEME    scheme for printed Sanskrit: slp1 hk itrans iast deva
          -d, --dict CODES       dictionaries, comma separated (repeatable), or 'all'
          -e, --exact            exact headword match (no anusvara/visarga normalisation)
          -l, --list             only list matching headwords and their dictionaries
          -x, --expand           explain abbreviations: "m. ⟨masculine⟩", "MBh. ⟨Mahābhārata⟩"
          -n, --suggestions N    number of "did you mean" candidates
              --no-color         plain text output (for scripts / AI agents); also $NO_COLOR
              --color WHEN       always (default) | auto (only on a terminal) | never
              --no-pager         never page the output
              --data-dir DIR     csl-orig v02 directory
              --index FILE       index file
              --rebuild          (index) discard and rebuild everything
              --init             (config) write a commented template
          -h, --help             this help
              --version          print the version

        Config file: ~/.config/ds/config.json (see `ds config --init`); env DS_<KEY> overrides it.
        """;

    sealed class Args
    {
        public string Cmd = "search";
        public List<string> Words = [];
        public bool Exact, List, NoPager, Rebuild, Init;
        public Dictionary<string, string> Overrides = [];
        public List<string> DictArgs = [];
    }

    public static int Main(string[] argv)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (OperatingSystem.IsWindows()) WindowsConsole.EnableAnsi();
        Args a;
        try
        {
            a = Parse(argv);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"ds: {ex.Message}\nTry `ds --help`.");
            return 2;
        }
        if (a.Cmd == "help") { Console.Write(Usage); return 0; }
        if (a.Cmd == "version") { Console.WriteLine($"ds {Version}"); return 0; }

        Config cfg;
        try
        {
            cfg = Config.Load();
            foreach (var (k, v) in a.Overrides) cfg.Set(k, v);
            if (a.DictArgs.Count > 0) cfg.Set("dicts", string.Join(",", a.DictArgs));
            cfg.Validate();
        }
        catch (Exception ex) when (ex is ConfigException or System.Text.Json.JsonException)
        {
            Console.Error.WriteLine($"ds: config error: {ex.Message}");
            return 2;
        }

        try
        {
            return a.Cmd switch
            {
                "search" => Search(a, cfg, a.Overrides.ContainsKey("color")),
                "index" => IndexCmd(a, cfg),
                "dicts" => DictsCmd(cfg),
                "config" => ConfigCmd(a, cfg),
                "translit" => TranslitCmd(a, cfg),
                "abbr" => AbbrCmd(a, cfg),
                _ => 2,
            };
        }
        catch (UserError ex)
        {
            Console.Error.WriteLine($"ds: {ex.Message}");
            return 2;
        }
        catch (IOException ex) when (ex.Message.Contains("pipe", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }
    }

    static Args Parse(string[] argv)
    {
        var a = new Args();
        int i = 0;
        if (argv.Length > 0 && Commands.Contains(argv[0])) { a.Cmd = argv[0]; i = 1; }
        string Value(string opt) => ++i < argv.Length ? argv[i] : throw new ArgumentException($"{opt} needs a value");
        for (; i < argv.Length; i++)
        {
            var arg = argv[i];
            string? inline = null;
            if (arg.StartsWith("--") && arg.Contains('='))
            {
                inline = arg[(arg.IndexOf('=') + 1)..];
                arg = arg[..arg.IndexOf('=')];
            }
            string Val(string opt) => inline ?? Value(opt);
            switch (arg)
            {
                case "-h" or "--help": a.Cmd = "help"; return a;
                case "--version": a.Cmd = "version"; return a;
                case "-i" or "--input": a.Overrides["input"] = Val(arg); break;
                case "-o" or "--output": a.Overrides["output"] = Val(arg); break;
                case "-d" or "--dict": a.DictArgs.Add(Val(arg)); break;
                case "-n" or "--suggestions": a.Overrides["suggestions"] = Val(arg); break;
                case "--color": a.Overrides["color"] = Val(arg); break;
                case "--no-color": a.Overrides["color"] = "never"; break;
                case "--data-dir": a.Overrides["data_dir"] = Val(arg); break;
                case "--index": a.Overrides["index"] = Val(arg); break;
                case "-e" or "--exact": a.Exact = true; break;
                case "-l" or "--list": a.List = true; break;
                case "-x" or "--expand": a.Overrides["expand"] = "true"; break;
                case "--no-pager": a.NoPager = true; break;
                case "--rebuild": a.Rebuild = true; break;
                case "--init": a.Init = true; break;
                case "--": a.Words.AddRange(argv[(i + 1)..]); i = argv.Length; break;
                default:
                    if (arg.StartsWith('-') && arg.Length > 1) throw new ArgumentException($"unknown option {arg}");
                    a.Words.Add(arg);
                    break;
            }
        }
        if (a.Cmd is "search" or "translit" or "abbr" && a.Words.Count == 0)
        {
            if (a.Cmd == "search" && argv.Length == 0) { a.Cmd = "help"; return a; }
            throw new ArgumentException($"{a.Cmd}: missing text");
        }
        return a;
    }

    sealed class UserError(string message) : Exception(message);

    // --- shared -----------------------------------------------------------

    static List<string> SelectedDicts(Config cfg)
    {
        var present = DictIndex.AvailableDicts(cfg.DataDir);
        if (present.Count == 0)
            throw new UserError($"no dictionaries found in {cfg.DataDir} (set data_dir or --data-dir)");
        if (cfg.Dicts == null) return Dicts.Order(present);
        var unknown = cfg.Dicts.Where(d => !present.Contains(d)).ToList();
        if (unknown.Count > 0) throw new UserError($"unknown dictionary: {string.Join(", ", unknown)} (see `ds dicts`)");
        return cfg.Dicts.Distinct().ToList();
    }

    static DictIndex OpenIndex(Config cfg, List<string> codes, bool rebuild = false)
    {
        if (rebuild)
            foreach (var suffix in new[] { "", "-wal", "-shm" })
                if (File.Exists(cfg.Index + suffix)) File.Delete(cfg.Index + suffix);
        var idx = new DictIndex(cfg.Index, cfg.DataDir);
        var stale = idx.Stale(codes);
        if (stale.Count > 0 && (cfg.AutoIndex || rebuild)) idx.Build(stale, Console.Error);
        else if (stale.Count > 0)
            Console.Error.WriteLine($"ds: index is stale for {string.Join(", ", stale)}; run `ds index`");
        return idx;
    }

    /// <summary>Colour is on by default, even when piped (less -R renders it);
    /// --no-color, color=never or $NO_COLOR (unless --color was given) turn it off.</summary>
    static bool UseColor(Config cfg, bool explicitFlag)
    {
        if (cfg.Color == "never") return false;
        if (!explicitFlag && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR"))) return false;
        return cfg.Color == "always" || !Console.IsOutputRedirected;
    }

    static int TermWidth(Config cfg)
    {
        if (cfg.Width > 0) return cfg.Width;
        try { return Console.IsOutputRedirected ? 100 : Math.Min(100, Console.WindowWidth); }
        catch (IOException) { return 100; }
    }

    static void Emit(string text, Config cfg, bool noPager)
    {
        int height = 24;
        try { if (!Console.IsOutputRedirected) height = Console.WindowHeight; } catch (IOException) { }
        int lines = text.Count(c => c == '\n');
        if (noPager || cfg.Pager == "never" || Console.IsOutputRedirected || lines < height - 1)
        {
            Console.Out.Write(text);
            return;
        }
        var cmd = cfg.Pager == "auto"
            ? (Environment.GetEnvironmentVariable("PAGER") is { Length: > 0 } p ? p : "less -RFX")
            : cfg.Pager;
        var parts = cmd.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        try
        {
            var psi = new ProcessStartInfo(parts[0], parts.Length > 1 ? parts[1] : "")
            {
                RedirectStandardInput = true,
                UseShellExecute = false,
                StandardInputEncoding = new UTF8Encoding(false),
            };
            using var proc = Process.Start(psi)!;
            try
            {
                proc.StandardInput.Write(text);
                proc.StandardInput.Close();
            }
            catch (IOException) { /* pager quit early */ }
            proc.WaitForExit();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Console.Out.Write(text);
        }
    }

    // --- commands ---------------------------------------------------------

    static int Search(Args a, Config cfg, bool explicitColor)
    {
        var codes = SelectedDicts(cfg);
        using var idx = OpenIndex(cfg, codes);
        var raw = string.Join(' ', a.Words);
        var scheme = Translit.DetectScheme(raw, cfg.Input);
        var slp1 = Translit.ToSlp1(raw, scheme);
        var r = new Renderer(cfg.Output, UseColor(cfg, explicitColor), TermWidth(cfg), cfg.Expand);
        var o = new StringBuilder();

        void ShowKeys(IEnumerable<KeyHit> rows, string heading)
        {
            o.AppendLine(r.Style("meta", heading));
            foreach (var h in rows)
            {
                var word = h.Kind == DictIndex.KindEnglish ? h.Key : Translit.FromSlp1(h.Key, cfg.Output);
                var pad = new string(' ', Math.Max(1, 28 - Renderer.VisibleLength(word)));
                o.AppendLine($"  {r.Style("head", word)}{pad}{r.Style("meta", string.Join(' ', h.Dicts))}");
            }
        }

        if (raw.IndexOfAny(['*', '?', '[']) >= 0)
        {
            var rows = idx.Glob(slp1, raw, codes, cfg.Limit);
            if (rows.Count == 0)
            {
                Console.Error.WriteLine($"ds: no headword matches '{raw}'");
                return 1;
            }
            ShowKeys(rows, $"{rows.Count} headword(s) matching '{raw}'" + (rows.Count >= cfg.Limit ? $" (limit {cfg.Limit})" : ""));
            Emit(o.ToString(), cfg, a.NoPager);
            return 0;
        }

        var entries = idx.Lookup(slp1, raw, codes, a.Exact);
        if (entries.Count == 0)
        {
            var msg = $"ds: no entry for '{raw}'";
            if (scheme != "slp1") msg += $" ({scheme} → SLP1 '{slp1}')";
            Console.Error.WriteLine(msg);
            var sugg = idx.Suggest(slp1, raw, codes, cfg.Suggestions);
            if (sugg.Count > 0)
            {
                ShowKeys(sugg, "Did you mean:");
                Console.Out.Write(o.ToString());
            }
            return 1;
        }

        var byDict = entries.GroupBy(e => e.Dict).ToDictionary(g => g.Key, g => g.ToList());

        if (a.List)
        {
            var rows = entries
                // kosha records are keyed by their first synonym; list them under the query instead
                .GroupBy(e => (K1: Dicts.SynonymLexicons.Contains(e.Dict) ? Translit.NormKey(slp1) : e.K1,
                               Kind: Dicts.EnglishHeadwords.Contains(e.Dict) ? DictIndex.KindEnglish : 0))
                .Select(g => new KeyHit(g.Key.K1, g.Key.Kind, Dicts.Order(g.Select(e => e.Dict))));
            ShowKeys(rows, $"{entries.Count} entries in {byDict.Count} dictionaries");
            Emit(o.ToString(), cfg, a.NoPager);
            return 0;
        }

        foreach (var code in codes)
        {
            if (!byDict.TryGetValue(code, out var es)) continue;
            var title = $"{code} · {Dicts.Title(code)}";
            o.AppendLine(r.Style("dict", title));
            o.AppendLine(r.Style("meta", new string('─', title.Length)));
            foreach (var e in es)
            {
                var body = idx.ReadBody(e);
                var note = "";
                var m = Renderer.LBodyRe().Match(body);
                if (m.Success && idx.ByLNum(code, m.Groups[1].Value) is { } target)
                {
                    // alternate headword: its text lives in another record
                    body = idx.ReadBody(target);
                    note = $" → {r.Headword(code, target.K1, target.K2)}";
                }
                var hom = e.Hom.Length > 0 ? " " + r.Style("hom", e.Hom) : "";
                o.AppendLine($"  {r.Style("head", r.Headword(code, e.K1, e.K2))}{hom}  {r.Style("meta", $"[L{e.LNum}, p. {e.Pc}]{note}")}");
                o.AppendLine(r.Body(code, body));
            }
            o.AppendLine();
        }
        Emit(o.ToString(), cfg, a.NoPager);
        return 0;
    }

    static int IndexCmd(Args a, Config cfg)
    {
        var codes = SelectedDicts(cfg);
        cfg.AutoIndex = true;
        using var idx = OpenIndex(cfg, codes, a.Rebuild);
        var counts = idx.Counts();
        long total = codes.Sum(c => counts.GetValueOrDefault(c));
        Console.WriteLine($"ds: index {cfg.Index} up to date ({codes.Count} dictionaries, {total} entries)");
        return 0;
    }

    static int DictsCmd(Config cfg)
    {
        var present = DictIndex.AvailableDicts(cfg.DataDir);
        var counts = new Dictionary<string, long>();
        if (File.Exists(cfg.Index))
        {
            using var idx = new DictIndex(cfg.Index, cfg.DataDir);
            counts = idx.Counts();
        }
        var chosen = SelectedDicts(cfg).ToHashSet();
        foreach (var code in Dicts.Order(present))
        {
            var tags = new List<string>();
            if (Dicts.EnglishHeadwords.Contains(code)) tags.Add("English headwords");
            if (Dicts.SynonymLexicons.Contains(code)) tags.Add("synonym kosha");
            var extra = tags.Count > 0 ? $"  ({string.Join(", ", tags)})" : "";
            var n = counts.TryGetValue(code, out var c) ? c.ToString() : "-";
            Console.WriteLine($"{(chosen.Contains(code) ? '*' : ' ')} {code,-6} {n,7}  {Dicts.Title(code)}{extra}");
        }
        Console.WriteLine("\n* = searched by default (config \"dicts\"); counts appear after `ds index`.");
        return 0;
    }

    static int ConfigCmd(Args a, Config cfg)
    {
        if (a.Init)
        {
            if (File.Exists(Config.ConfigPath))
            {
                Console.Error.WriteLine($"ds: {Config.ConfigPath} already exists; not overwriting");
                return 1;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Config.ConfigPath)!);
            var template = Config.Template;
            if (a.Overrides.TryGetValue("data_dir", out var dataDir)) // used by install.sh
                template = template.Replace("// \"data_dir\": \"/path/to/csl-orig/v02\",",
                    $"\"data_dir\": {System.Text.Json.JsonSerializer.Serialize(Path.GetFullPath(dataDir))},");
            File.WriteAllText(Config.ConfigPath, template + "\n", new UTF8Encoding(false));
            Console.WriteLine($"ds: wrote {Config.ConfigPath}");
            return 0;
        }
        Console.WriteLine($"# config file: {Config.ConfigPath} ({(File.Exists(Config.ConfigPath) ? "found" : "not present")})");
        if (cfg.Sources.Count > 0) Console.WriteLine($"# sources: {string.Join(", ", cfg.Sources)}");
        Console.WriteLine(cfg);
        return 0;
    }

    /// <summary>ds abbr DICT            – the dictionary's whole table
    /// ds abbr DICT ABBR...    – the given abbreviations / sources</summary>
    static int AbbrCmd(Args a, Config cfg)
    {
        var code = a.Words[0];
        var t = AbbrTable.For(code);
        if (t.IsEmpty)
        {
            Console.Error.WriteLine($"ds: no abbreviation table for '{code}' (available: {string.Join(" ", AbbrTable.Available())})");
            return 1;
        }
        var color = UseColor(cfg, a.Overrides.ContainsKey("color"));
        var r = new Renderer(cfg.Output, color, TermWidth(cfg));
        var o = new StringBuilder();
        void Row(string key, string exp) =>
            o.AppendLine($"  {r.Style("head", key)}{new string(' ', Math.Max(1, 16 - Renderer.VisibleLength(key)))}{exp}");

        if (a.Words.Count == 1)
        {
            if (t.Abbreviations.Count > 0)
            {
                o.AppendLine(r.Style("dict", $"{code} · abbreviations ({t.Abbreviations.Count})"));
                foreach (var (k, v) in t.Abbreviations.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)) Row(k, v);
            }
            if (t.Sources.Count > 0)
            {
                o.AppendLine(r.Style("dict", $"{code} · literary sources ({t.Sources.Count})"));
                foreach (var (k, v) in t.Sources.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)) Row(k, v);
            }
            Emit(o.ToString(), cfg, a.NoPager);
            return 0;
        }
        int missing = 0;
        foreach (var q in a.Words.Skip(1))
        {
            if (t.ExpandAbbreviation(q) is { } exp) Row(q, exp);
            else if (t.ExpandSource(q) is { } src) Row(src.Key, src.Expansion);
            else { Row(q, r.Style("meta", "(unknown)")); missing++; }
        }
        Console.Out.Write(o.ToString());
        return missing == a.Words.Count - 1 ? 1 : 0;
    }

    static int TranslitCmd(Args a, Config cfg)
    {
        var text = string.Join(' ', a.Words);
        Console.WriteLine(Translit.Transliterate(text, Translit.DetectScheme(text, cfg.Input), cfg.Output));
        return 0;
    }
}
