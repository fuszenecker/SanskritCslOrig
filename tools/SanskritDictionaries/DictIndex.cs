using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace SanskritDictionaries;

public sealed record Entry(long Id, string Dict, string LNum, string K1, string K2, string Hom, string Pc, long Off, int Len);

/// <summary>A headword key plus the dictionaries it occurs in (for listings and suggestions).</summary>
public sealed record KeyHit(string Key, int Kind, List<string> Dicts);

/// <summary>
/// SQLite headword index over v02/&lt;code&gt;/&lt;code&gt;.txt. It stores only
/// keys and the byte span of every record in its source file; entry text is
/// always read from the source at display time, so the index stays small and
/// what is shown is exactly what is on disk. Each dictionary's file size and
/// mtime are recorded; a changed file makes just that dictionary stale.
/// </summary>
public sealed partial class DictIndex : IDisposable
{
    public const int IndexVersion = 1;
    public const int KindHeadword = 0, KindSynonym = 1, KindEnglish = 2;

    const string Schema = """
        CREATE TABLE IF NOT EXISTS meta(dict TEXT PRIMARY KEY, path TEXT, size INTEGER, mtime INTEGER, entries INTEGER);
        CREATE TABLE IF NOT EXISTS entries(id INTEGER PRIMARY KEY, dict TEXT, lnum TEXT, k1 TEXT, k2 TEXT,
                                           hom TEXT, pc TEXT, off INTEGER, len INTEGER);
        CREATE TABLE IF NOT EXISTS keys(key TEXT, norm TEXT, loose TEXT, kind INTEGER, entry INTEGER);
        """;
    const string Indexes = """
        CREATE INDEX IF NOT EXISTS entries_dict_l ON entries(dict, lnum);
        CREATE INDEX IF NOT EXISTS keys_key ON keys(key);
        CREATE INDEX IF NOT EXISTS keys_norm ON keys(norm);
        CREATE INDEX IF NOT EXISTS keys_loose ON keys(loose);
        CREATE INDEX IF NOT EXISTS keys_entry ON keys(entry);
        """;
    static readonly string[] IndexNames = ["entries_dict_l", "keys_key", "keys_norm", "keys_loose", "keys_entry"];

    [GeneratedRegex("<([A-Za-z0-9]+)>([^<]*)")] private static partial Regex FieldRe();
    [GeneratedRegex(@"<syns>(?:<s>)?([^<\n]*)")] private static partial Regex SynsRe();

    readonly SqliteConnection _db;
    public string DataDir { get; }

    public DictIndex(string path, string dataDir)
    {
        DataDir = dataDir;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        _db.Open();
        Exec("PRAGMA journal_mode=WAL");
        if (Scalar<long>("PRAGMA user_version") != IndexVersion)
        {
            Exec("DROP TABLE IF EXISTS meta; DROP TABLE IF EXISTS entries; DROP TABLE IF EXISTS keys;");
            Exec($"PRAGMA user_version={IndexVersion}");
        }
        Exec(Schema);
        Exec(Indexes);
    }

    public void Dispose() => _db.Dispose();

    public static List<string> AvailableDicts(string dataDir) =>
        !Directory.Exists(dataDir)
            ? []
            : Directory.GetDirectories(dataDir)
                .Select(Path.GetFileName)
                .Where(n => n != null && File.Exists(SourcePath(dataDir, n)))
                .Select(n => n!)
                .Order(StringComparer.Ordinal)
                .ToList();

    public static string SourcePath(string dataDir, string code) => Path.Combine(dataDir, code, code + ".txt");

    // --- helpers ----------------------------------------------------------

    void Exec(string sql, params (string, object?)[] args)
    {
        using var cmd = Cmd(sql, args);
        cmd.ExecuteNonQuery();
    }

    T Scalar<T>(string sql, params (string, object?)[] args)
    {
        using var cmd = Cmd(sql, args);
        var v = cmd.ExecuteScalar();
        return v is null or DBNull ? default! : (T)Convert.ChangeType(v, typeof(T));
    }

    SqliteCommand Cmd(string sql, (string, object?)[] args)
    {
        var cmd = _db.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, val) in args) cmd.Parameters.AddWithValue(name, val ?? DBNull.Value);
        return cmd;
    }

    /// <summary>Adds the dictionary codes as @d0..@dN and returns "@d0,@d1,…".</summary>
    static string InList(SqliteCommand cmd, IReadOnlyList<string> codes)
    {
        var names = new string[codes.Count];
        for (int i = 0; i < codes.Count; i++)
        {
            names[i] = "@d" + i;
            cmd.Parameters.AddWithValue(names[i], codes[i]);
        }
        return string.Join(",", names);
    }

    // --- maintenance ------------------------------------------------------

    public List<string> Stale(IEnumerable<string> codes)
    {
        var meta = new Dictionary<string, (long, long)>();
        using (var cmd = Cmd("SELECT dict, size, mtime FROM meta", []))
        using (var r = cmd.ExecuteReader())
            while (r.Read()) meta[r.GetString(0)] = (r.GetInt64(1), r.GetInt64(2));
        return codes.Where(c =>
        {
            var fi = new FileInfo(SourcePath(DataDir, c));
            return !meta.TryGetValue(c, out var m) || m != (fi.Length, fi.LastWriteTimeUtc.Ticks);
        }).ToList();
    }

    public void Build(IReadOnlyList<string> codes, TextWriter? log)
    {
        bool bulk = codes.Count > 3;
        if (bulk) // bulk insert is much faster without secondary indexes
            foreach (var n in IndexNames) Exec($"DROP INDEX IF EXISTS {n}");
        foreach (var code in codes)
        {
            log?.Write($"ds: indexing {code} …");
            log?.Flush();
            var n = BuildOne(code);
            log?.WriteLine($" {n} entries");
        }
        if (bulk)
        {
            log?.WriteLine("ds: building lookup indexes …");
            Exec(Indexes);
        }
        Exec("PRAGMA optimize");
    }

    int BuildOne(string code)
    {
        var path = SourcePath(DataDir, code);
        var fi = new FileInfo(path);
        var bytes = File.ReadAllBytes(path);
        bool synonyms = Dicts.SynonymLexicons.Contains(code);
        bool english = Dicts.EnglishHeadwords.Contains(code);

        using var tx = _db.BeginTransaction();
        Exec("DELETE FROM keys WHERE entry IN (SELECT id FROM entries WHERE dict=@c)", ("@c", code));
        Exec("DELETE FROM entries WHERE dict=@c", ("@c", code));
        Exec("DELETE FROM meta WHERE dict=@c", ("@c", code));
        long nextId = Scalar<long>("SELECT coalesce(max(id),0) FROM entries") + 1;

        using var insE = Cmd("INSERT INTO entries VALUES (@id,@d,@l,@k1,@k2,@h,@pc,@off,@len)", []);
        using var insK = Cmd("INSERT INTO keys VALUES (@key,@norm,@loose,@kind,@e)", []);
        var pE = new[] { "@id", "@d", "@l", "@k1", "@k2", "@h", "@pc", "@off", "@len" }
            .Select(n => insE.Parameters.AddWithValue(n, DBNull.Value)).ToArray();
        var pK = new[] { "@key", "@norm", "@loose", "@kind", "@e" }
            .Select(n => insK.Parameters.AddWithValue(n, DBNull.Value)).ToArray();
        insE.Prepare();
        insK.Prepare();

        void AddKey(string key, string norm, string loose, int kind, long e)
        {
            pK[0].Value = key; pK[1].Value = norm; pK[2].Value = loose; pK[3].Value = kind; pK[4].Value = e;
            insK.ExecuteNonQuery();
        }

        int count = 0;
        Dictionary<string, string>? head = null;
        long start = 0;
        var bodyLines = new List<string>();
        long pos = 0;
        while (pos < bytes.Length)
        {
            int nl = Array.IndexOf(bytes, (byte)'\n', (int)pos);
            long end = nl < 0 ? bytes.Length : nl + 1;
            var line = bytes.AsSpan((int)pos, (int)(end - pos));
            if (line.StartsWith("<L>"u8))
            {
                head = FieldRe().Matches(Encoding.UTF8.GetString(line))
                    .GroupBy(m => m.Groups[1].Value)
                    .ToDictionary(g => g.Key, g => g.First().Groups[2].Value.TrimEnd('\r', '\n'));
                start = end;
                bodyLines.Clear();
            }
            else if (line.StartsWith("<LEND>"u8) && head != null)
            {
                long id = nextId++;
                var k1 = head.GetValueOrDefault("k1", "");
                var k2 = head.GetValueOrDefault("k2", k1);
                List<string> words = [];
                if (synonyms && k1.Length == 0)
                {
                    words = SynonymWords(bodyLines);
                    k1 = k2 = words.FirstOrDefault() ?? "";
                }
                object[] vals = [id, code, head.GetValueOrDefault("L", ""), k1, k2,
                                 head.GetValueOrDefault("h", ""), head.GetValueOrDefault("pc", ""), start, pos - start];
                for (int i = 0; i < vals.Length; i++) pE[i].Value = vals[i];
                insE.ExecuteNonQuery();
                if (english)
                {
                    var low = k1.ToLowerInvariant();
                    AddKey(low, low, low, KindEnglish, id);
                }
                else if (k1.Length > 0)
                {
                    var k = Translit.StripAccents(k1);
                    AddKey(k, Translit.NormKey(k), Translit.LooseKey(k), KindHeadword, id);
                }
                foreach (var w in words)
                    AddKey(w, Translit.NormKey(w), Translit.LooseKey(w), KindSynonym, id);
                count++;
                head = null;
            }
            else if (head != null && synonyms)
            {
                bodyLines.Add(Encoding.UTF8.GetString(line));
            }
            pos = end;
        }
        Exec("INSERT INTO meta VALUES (@d,@p,@s,@m,@n)",
            ("@d", code), ("@p", path), ("@s", fi.Length), ("@m", fi.LastWriteTimeUtc.Ticks), ("@n", count));
        tx.Commit();
        return count;
    }

    static List<string> SynonymWords(IEnumerable<string> lines)
    {
        var words = new List<string>();
        foreach (var line in lines)
            foreach (Match m in SynsRe().Matches(line))
                foreach (var item in m.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    var i = item.LastIndexOf('-');
                    var w = Translit.StripAccents(i > 0 ? item[..i] : item);
                    if (w.Length > 0 && !words.Contains(w)) words.Add(w);
                }
        return words;
    }

    public Dictionary<string, long> Counts()
    {
        var d = new Dictionary<string, long>();
        using var cmd = Cmd("SELECT dict, entries FROM meta", []);
        using var r = cmd.ExecuteReader();
        while (r.Read()) d[r.GetString(0)] = r.GetInt64(1);
        return d;
    }

    // --- queries ----------------------------------------------------------

    static Entry ReadEntry(SqliteDataReader r) => new(
        r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
        r.GetString(5), r.GetString(6), r.GetInt64(7), r.GetInt32(8));

    /// <summary>Headword lookup. Sanskrit keys match the SLP1 query (exactly, or
    /// via NormKey); English-headword dictionaries match the raw query.</summary>
    public List<Entry> Lookup(string slp1, string raw, IReadOnlyList<string> codes, bool exact)
    {
        var col = exact ? "key" : "norm";
        var q = exact ? Translit.StripAccents(slp1) : Translit.NormKey(slp1);
        using var cmd = Cmd("", [("@q", q), ("@raw", raw.Trim().ToLowerInvariant())]);
        var inList = InList(cmd, codes);
        cmd.CommandText =
            $"SELECT DISTINCT e.* FROM keys k JOIN entries e ON e.id = k.entry " +
            $"WHERE ((k.kind < 2 AND k.{col} = @q) OR (k.kind = 2 AND k.key = @raw)) " +
            $"AND e.dict IN ({inList}) ORDER BY e.id";
        var list = new List<Entry>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadEntry(r));
        return list;
    }

    /// <summary>Wildcard (SQLite GLOB) headword listing.</summary>
    public List<KeyHit> Glob(string slp1Pattern, string rawPattern, IReadOnlyList<string> codes, int limit)
    {
        using var cmd = Cmd("", [("@p", slp1Pattern), ("@raw", rawPattern.ToLowerInvariant()), ("@lim", limit)]);
        var inList = InList(cmd, codes);
        cmd.CommandText =
            $"SELECT k.key, k.kind, group_concat(DISTINCT e.dict) FROM keys k JOIN entries e ON e.id = k.entry " +
            $"WHERE ((k.kind < 2 AND k.key GLOB @p) OR (k.kind = 2 AND k.key GLOB @raw)) " +
            $"AND e.dict IN ({inList}) GROUP BY k.key, k.kind ORDER BY k.key LIMIT @lim";
        var list = new List<KeyHit>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new KeyHit(r.GetString(0), r.GetInt32(1), Dicts.Order(r.GetString(2).Split(','))));
        return list;
    }

    public Entry? ByLNum(string code, string lnum)
    {
        using var cmd = Cmd("SELECT * FROM entries WHERE dict=@d AND lnum=@l ORDER BY id LIMIT 1", [("@d", code), ("@l", lnum)]);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadEntry(r) : null;
    }

    /// <summary>"Did you mean": headwords whose phonetic skeleton (LooseKey) is
    /// equal or within a small edit distance (with transpositions) of the query's.</summary>
    public List<KeyHit> Suggest(string slp1, string raw, IReadOnlyList<string> codes, int n)
    {
        if (n <= 0) return [];
        var targets = new List<(string Target, string KindCond)> { (Translit.LooseKey(slp1), "k.kind < 2") };
        if (raw.Trim().Length > 0) targets.Add((raw.Trim().ToLowerInvariant(), "k.kind = 2"));

        var scored = new Dictionary<(string Key, int Kind), int>();
        foreach (var (target, kindCond) in targets)
        {
            if (target.Length == 0) continue;
            int maxDist = Math.Max(1, (int)Math.Round(target.Length * 0.3));
            using var cmd = Cmd("", [("@lo", target[..1]), ("@hi", ((char)(target[0] + 1)).ToString()),
                                     ("@minl", Math.Max(1, target.Length - maxDist)), ("@maxl", target.Length + maxDist)]);
            var inList = InList(cmd, codes);
            // Bucket by first letter of the skeleton (an index range scan), then filter by length.
            cmd.CommandText =
                $"SELECT DISTINCT k.loose, k.key, k.kind FROM keys k JOIN entries e ON e.id = k.entry " +
                $"WHERE {kindCond} AND k.loose >= @lo AND k.loose < @hi " +
                $"AND length(k.loose) BETWEEN @minl AND @maxl AND e.dict IN ({inList})";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var loose = r.GetString(0);
                int d = Levenshtein(loose, target, maxDist);
                if (d > maxDist) continue;
                // headwords and kosha synonyms are both Sanskrit keys: merge them
                var kind = r.GetInt32(2) == KindEnglish ? KindEnglish : KindHeadword;
                var k = (r.GetString(1), kind);
                if (!scored.TryGetValue(k, out var old) || d < old) scored[k] = d;
            }
        }
        var best = scored
            .OrderBy(kv => kv.Value)
            .ThenBy(kv => kv.Key.Key.Length)
            .ThenBy(kv => kv.Key.Key, StringComparer.Ordinal)
            .Take(n);
        var list = new List<KeyHit>();
        foreach (var ((key, kind), _) in best)
        {
            using var cmd = Cmd("", [("@k", key)]);
            var inList = InList(cmd, codes);
            var kindCond = kind == KindEnglish ? "k.kind = 2" : "k.kind < 2";
            cmd.CommandText = $"SELECT DISTINCT e.dict FROM keys k JOIN entries e ON e.id = k.entry " +
                              $"WHERE k.key = @k AND {kindCond} AND e.dict IN ({inList})";
            var ds = new List<string>();
            using var r = cmd.ExecuteReader();
            while (r.Read()) ds.Add(r.GetString(0));
            list.Add(new KeyHit(key, kind, Dicts.Order(ds)));
        }
        return list;
    }

    /// <summary>Edit distance where insertion, deletion, substitution and the
    /// transposition of two adjacent letters each cost 1 (optimal string
    /// alignment / restricted Damerau-Levenshtein), so the typo "abel" is one
    /// step from "able". Returns max+1 as soon as the distance must exceed max.</summary>
    public static int Levenshtein(string a, string b, int max)
    {
        if (Math.Abs(a.Length - b.Length) > max) return max + 1;
        var prev2 = new int[b.Length + 1];
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            int rowMin = cur[0];
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                int v = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    v = Math.Min(v, prev2[j - 2] + 1);
                cur[j] = v;
                rowMin = Math.Min(rowMin, v);
            }
            if (rowMin > max) return max + 1;
            (prev2, prev, cur) = (prev, cur, prev2);
        }
        return prev[b.Length];
    }

    public string ReadBody(Entry e)
    {
        using var fs = File.OpenRead(SourcePath(DataDir, e.Dict));
        fs.Seek(e.Off, SeekOrigin.Begin);
        var buf = new byte[e.Len];
        fs.ReadExactly(buf);
        return Encoding.UTF8.GetString(buf);
    }
}
