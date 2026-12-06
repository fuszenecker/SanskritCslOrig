using System.Text.Json;

namespace SanskritDictionaries;

/// <summary>Configuration: built-in defaults &lt; config file &lt; DS_* environment &lt; CLI flags.</summary>
public sealed class Config
{
    public string Input { get; set; } = "hk";
    public string Output { get; set; } = "iast";
    /// <summary>null = all dictionaries.</summary>
    public List<string>? Dicts { get; set; }
    public string DataDir { get; set; } = DefaultDataDir();
    public string Index { get; set; } = Path.Combine(CacheHome(), "ds", "index.sqlite");
    public bool AutoIndex { get; set; } = true;
    public string Color { get; set; } = "always";
    public string Pager { get; set; } = "auto";
    public int Width { get; set; }
    public int Suggestions { get; set; } = 10;
    public int Limit { get; set; } = 200;
    public bool Expand { get; set; }
    public List<string> Sources { get; } = [];

    /// <summary>Evaluated on every use, so XDG_CONFIG_HOME / %APPDATA% changes are honoured.</summary>
    public static string ConfigPath => Path.Combine(ConfigHome(), "ds", "config.json");

    /// <summary>Where the Linux packages (.deb/.rpm) install the dictionary sources.</summary>
    public const string PackagedDataDir = "/usr/share/sanskrit-dictionaries/v02";

    static readonly string[] Keys =
        ["input", "output", "dicts", "data_dir", "index", "auto_index", "color", "pager", "width", "suggestions", "limit", "expand"];

    public const string Template = """
        // ds — offline Cologne dictionary lookup. All keys are optional.
        // Comments and trailing commas are allowed in this file.
        {
          // Scheme of what you type: slp1 | hk | itrans | iast | deva
          // (Devanagari and IAST queries are auto-detected regardless of this.)
          "input": "hk",

          // Scheme used to print Sanskrit: slp1 | hk | itrans | iast | deva
          "output": "iast",

          // Dictionaries to search, in display order, or "all".
          "dicts": "all",
          // "dicts": ["mw", "ap90", "pw", "cae"],

          // Where the csl-orig v02 directory lives, and where the index is kept.
          // "data_dir": "/path/to/csl-orig/v02",
          // "index": "~/.cache/ds/index.sqlite",

          "auto_index": true,   // re-index a dictionary automatically when its file changed
          "color": "always",    // always | auto (only on a terminal) | never; --no-color / $NO_COLOR also turn it off
          "pager": "auto",      // auto | never | a command, e.g. "less -R"
          "width": 0,           // 0 = terminal width (capped at 100)
          "suggestions": 10,    // how many "did you mean" candidates
          "limit": 200,         // max headwords listed for wildcard queries
          "expand": false,      // always expand abbreviations (like --expand)
        }
        """;

    // XDG on Linux/macOS; %APPDATA% / %LOCALAPPDATA% on Windows (unless XDG_* is set explicitly).
    static string ConfigHome() => OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is null
        ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
        : Xdg("XDG_CONFIG_HOME", ".config");

    static string CacheHome() => OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("XDG_CACHE_HOME") is null
        ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        : Xdg("XDG_CACHE_HOME", ".cache");

    static string Xdg(string var, string fallback)
    {
        var v = Environment.GetEnvironmentVariable(var);
        return string.IsNullOrEmpty(v)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), fallback)
            : v;
    }

    /// <summary>Walk up from the executable (and the current directory) looking for
    /// a v02/ directory: finds csl-orig/v02 from the source tree and
    /// &lt;install dir&gt;\v02 of the Windows installer. Then the Linux package
    /// location, else ./v02.</summary>
    static string DefaultDataDir()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
            {
                var cand = Path.Combine(dir.FullName, "v02");
                if (Directory.Exists(Path.Combine(cand, "mw")) || Directory.Exists(Path.Combine(cand, "ap90")))
                    return cand;
            }
        }
        return Directory.Exists(PackagedDataDir) ? PackagedDataDir : Path.GetFullPath("v02");
    }

    static string ExpandHome(string p) =>
        p.StartsWith("~/") ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), p[2..]) : p;

    public static Config Load()
    {
        var cfg = new Config();
        var path = Environment.GetEnvironmentVariable("DS_CONFIG") is { Length: > 0 } p ? p : ConfigPath;
        if (File.Exists(path))
        {
            var opts = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            using var doc = JsonDocument.Parse(File.ReadAllText(path), opts);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (!Keys.Contains(prop.Name)) throw new ConfigException($"{path}: unknown key '{prop.Name}'");
                cfg.Set(prop.Name, prop.Value);
            }
            cfg.Sources.Add(path);
        }
        foreach (var key in Keys)
        {
            var env = Environment.GetEnvironmentVariable("DS_" + key.ToUpperInvariant());
            if (env != null)
            {
                cfg.Set(key, env);
                cfg.Sources.Add("$DS_" + key.ToUpperInvariant());
            }
        }
        return cfg;
    }

    void Set(string key, JsonElement v)
    {
        switch (v.ValueKind)
        {
            case JsonValueKind.Array:
                if (key != "dicts") throw new ConfigException($"{key}: arrays only allowed for 'dicts'");
                Dicts = v.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => s.Length > 0).ToList();
                break;
            case JsonValueKind.True or JsonValueKind.False:
                Set(key, v.GetBoolean() ? "true" : "false");
                break;
            default:
                Set(key, v.ToString());
                break;
        }
    }

    public void Set(string key, string? value)
    {
        if (value == null) return;
        try
        {
            switch (key)
            {
                case "input": Input = value.ToLowerInvariant(); break;
                case "output": Output = value.ToLowerInvariant(); break;
                case "dicts":
                    Dicts = value.Trim().Equals("all", StringComparison.OrdinalIgnoreCase)
                        ? null
                        : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                    break;
                case "data_dir": DataDir = ExpandHome(value); break;
                case "index": Index = ExpandHome(value); break;
                case "auto_index": AutoIndex = value.ToLowerInvariant() is "1" or "true" or "yes" or "on"; break;
                case "color": Color = value.ToLowerInvariant(); break;
                case "pager": Pager = value; break;
                case "width": Width = int.Parse(value); break;
                case "suggestions": Suggestions = int.Parse(value); break;
                case "limit": Limit = int.Parse(value); break;
                case "expand": Expand = value.ToLowerInvariant() is "1" or "true" or "yes" or "on"; break;
                default: throw new ConfigException($"unknown key '{key}'");
            }
        }
        catch (FormatException)
        {
            throw new ConfigException($"{key}: expected a number, got '{value}'");
        }
    }

    public void Validate()
    {
        foreach (var (name, v) in new[] { ("input", Input), ("output", Output) })
            if (!Translit.Schemes.Contains(v))
                throw new ConfigException($"{name}: unknown scheme '{v}' (choose from {string.Join(", ", Translit.Schemes)})");
        if (Color is not ("auto" or "always" or "never"))
            throw new ConfigException($"color: expected auto|always|never, got '{Color}'");
    }

    public override string ToString() => string.Join("\n",
        $"input       = {Input}",
        $"output      = {Output}",
        $"dicts       = {(Dicts == null ? "all" : string.Join(",", Dicts))}",
        $"data_dir    = {DataDir}",
        $"index       = {Index}",
        $"auto_index  = {AutoIndex.ToString().ToLowerInvariant()}",
        $"color       = {Color}",
        $"pager       = {Pager}",
        $"width       = {Width}",
        $"suggestions = {Suggestions}",
        $"limit       = {Limit}",
        $"expand      = {Expand.ToString().ToLowerInvariant()}");
}

public sealed class ConfigException(string message) : Exception(message);
