using System.Text.RegularExpressions;
using SanskritDictionaries;

namespace SanskritDictionaries.Tests;

/// <summary>
/// Checks over the real csl-orig data (../../v02 relative to tools/). Inconclusive
/// when the data is not there. Run only these: dotnet test --filter TestCategory=RealData
/// </summary>
[TestClass]
[TestCategory("RealData")]
public sealed partial class RealDataTests
{
    static string? _data;
    static readonly Lazy<Dictionary<string, string>> Texts = new(() =>
        DictIndex.AvailableDicts(_data!).ToDictionary(c => c, c => File.ReadAllText(DictIndex.SourcePath(_data!, c))));

    [GeneratedRegex(@"^<L>([^<\n]*)(?:<[^\n]*)?\n(.*?)^<LEND>", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex RecordRe();
    [GeneratedRegex(@"<k1>([^<\n]*)")] private static partial Regex K1Re();
    [GeneratedRegex(@"\{[#%@]|[#%@]\}|<[a-zA-Z/][^>]*>|¦|\{\{")] private static partial Regex LeftoverRe();

    [ClassInitialize]
    public static void Init(TestContext _)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "v02", "mw", "mw.txt")))
            {
                _data = Path.Combine(dir.FullName, "v02");
                return;
            }
    }

    static void RequireData()
    {
        if (_data == null) Assert.Inconclusive("csl-orig v02 data not found above the test directory");
    }

    [TestMethod]
    public void EveryDictionaryIsKnown()
    {
        RequireData();
        var unknown = Texts.Value.Keys.Where(c => !Dicts.Titles.ContainsKey(c)).ToList();
        Assert.HasCount(0, unknown, "add to Dicts.Titles/Priority: " + string.Join(", ", unknown));
    }

    [TestMethod]
    public void HeadwordsRoundTripThroughEveryScheme()
    {
        RequireData();
        var pure = new Regex("^[aAiIuUfFxXeEoOkKgGNcCjJYwWqQRtTdDnpPbBmyrlvSzshLMH~']+$");
        var keys = Texts.Value
            .Where(kv => !Dicts.EnglishHeadwords.Contains(kv.Key))
            .SelectMany(kv => K1Re().Matches(kv.Value).Select(m => Translit.StripAccents(m.Groups[1].Value)))
            .Where(k => pure.IsMatch(k))
            .ToHashSet();
        Assert.IsGreaterThan(300_000, keys.Count);
        foreach (var scheme in Translit.Schemes)
        {
            var bad = keys.Where(k => Translit.ToSlp1(Translit.FromSlp1(k, scheme), scheme) != k).Take(10).ToList();
            Assert.HasCount(0, bad, $"{scheme}: {string.Join(" ", bad)}");
        }
    }

    [TestMethod]
    public void EveryEntryRendersWithoutRawMarkup()
    {
        RequireData();
        var r = new Renderer("iast", color: true, width: 100, expand: true);
        var failures = new List<string>();
        foreach (var (code, text) in Texts.Value)
        {
            int n = 0;
            foreach (Match m in RecordRe().Matches(text))
            {
                n++;
                string output;
                try
                {
                    output = r.Body(code, m.Groups[2].Value);
                }
                catch (Exception ex)
                {
                    failures.Add($"{code} L{m.Groups[1].Value}: {ex.GetType().Name} {ex.Message}");
                    continue;
                }
                if (LeftoverRe().Match(output.Replace("<x>", "")) is { Success: true } left)
                    failures.Add($"{code} L{m.Groups[1].Value}: '{left.Value}'");
            }
            Assert.IsGreaterThan(0, n, $"{code}: no records parsed");
        }
        Assert.HasCount(0, failures, string.Join("\n", failures.Take(20)));
    }

    [TestMethod]
    public void EveryLbodyTargetExists()
    {
        RequireData();
        var missing = new List<string>();
        foreach (var (code, text) in Texts.Value)
        {
            var lnums = RecordRe().Matches(text).Select(m => m.Groups[1].Value).ToHashSet();
            foreach (Match m in Renderer.LBodyRe().Matches(text))
                if (!lnums.Contains(m.Groups[1].Value)) missing.Add($"{code}: Lbody={m.Groups[1].Value}");
        }
        Assert.HasCount(0, missing, string.Join("\n", missing.Take(20)));
    }

    [TestMethod]
    public void KnownLookupsAgainstTheRealIndex()
    {
        RequireData();
        var dir = Directory.CreateTempSubdirectory("sd-real-").FullName;
        try
        {
            string[] codes = ["mw", "ap90", "skd", "ae", "abch", "pw"];
            using var idx = new DictIndex(Path.Combine(dir, "index.sqlite"), _data!);
            idx.Build(codes, log: null);
            Assert.IsTrue(idx.Lookup("kftvA", "", codes, false).Any(e => e.Dict == "mw"));
            Assert.IsTrue(idx.Lookup("akampana", "", codes, false).Any(e => e.Dict == "ap90"));  // akaMpana there
            Assert.IsTrue(idx.Lookup("deva", "", codes, false).Any(e => e.Dict == "skd"));       // devaH there
            Assert.IsTrue(idx.Lookup("", "able", codes, false).Any(e => e.Dict == "ae"));
            Assert.IsTrue(idx.Lookup("nAka", "", codes, false).Any(e => e.Dict == "abch"));
            Assert.AreEqual("kftvA", idx.Suggest("krtva", "krtva", codes, 3)[0].Key);
            var mw = idx.Lookup("kftvA", "", ["mw"], false)[0];
            StringAssert.Contains(new Renderer("iast", false, 100, true).Body("mw", idx.ReadBody(mw)),
                "ind.p. ⟨indeclinable participle⟩");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(dir, true);
        }
    }
}
