using SanskritDictionaries;

namespace SanskritDictionaries.Tests;

[TestClass]
public sealed class IndexTests
{
    Fixture _fx = null!;

    [TestInitialize]
    public void Setup() => _fx = new Fixture();

    [TestCleanup]
    public void Cleanup() => _fx.Dispose();

    DictIndex Build(out List<string> codes) => _fx.Build(out codes);

    [TestMethod]
    public void FindsHeadwordAndReadsBodyFromSource()
    {
        using var idx = Build(out var codes);
        var hits = idx.Lookup("kftvA", "kRtvA", codes, exact: false);
        Assert.HasCount(1, hits);
        StringAssert.Contains(idx.ReadBody(hits[0]), "having done");
    }

    [TestMethod]
    public void NormalisedMatchAcrossSpellings()
    {
        using var idx = Build(out var codes);
        Assert.HasCount(1, idx.Lookup("akaMpana", "", codes, exact: false));
        Assert.HasCount(0, idx.Lookup("akaMpana", "", codes, exact: true));
        Assert.AreEqual("skd", idx.Lookup("deva", "", codes, exact: false).Single().Dict);
    }

    [TestMethod]
    public void EnglishHeadwordsMatchRawQuery()
    {
        using var idx = Build(out var codes);
        Assert.AreEqual("ae", idx.Lookup(Translit.ToSlp1("Able", "hk"), "Able", codes, false).Single().Dict);
    }

    [TestMethod]
    public void KoshaSynonymsAreKeys()
    {
        using var idx = Build(out var codes);
        Assert.AreEqual("abch", idx.Lookup("nAka", "", codes, false).Single().Dict);
    }

    [TestMethod]
    public void SuggestsCloseHeadwords()
    {
        using var idx = Build(out var codes);
        var s = idx.Suggest(Translit.ToSlp1("krtva", "hk"), "krtva", codes, 5);
        Assert.AreEqual("kftvA", s[0].Key);
    }

    [TestMethod]
    public void GlobListsHeadwords()
    {
        using var idx = Build(out var codes);
        CollectionAssert.AreEqual(new[] { "akampana", "akampita" }, idx.Glob("akam*", "akam*", codes, 10).Select(h => h.Key).ToArray());
    }

    [TestMethod]
    public void ResolvesLbodyTargets()
    {
        using var idx = Build(out _);
        Assert.AreEqual("akampana", idx.ByLNum("mw", "2")!.K1);
    }

    [TestMethod]
    public void ChangedSourceMakesOnlyThatDictionaryStale()
    {
        using var idx = Build(out var codes);
        Assert.HasCount(0, idx.Stale(codes));
        File.AppendAllText(DictIndex.SourcePath(_fx.DataDir, "skd"), "\n");
        CollectionAssert.AreEqual(new[] { "skd" }, idx.Stale(codes));
    }
}

[TestClass]
public sealed class IndexMoreTests
{
    Fixture _fx = null!;

    [TestInitialize]
    public void Setup() => _fx = new Fixture();

    [TestCleanup]
    public void Cleanup() => _fx.Dispose();

    [TestMethod]
    public void RecordsSpanExactlyTheBody()
    {
        using var idx = _fx.Build(out var codes);
        var e = idx.Lookup("akampana", "", codes, false).Single();
        Assert.AreEqual("<s>a-kampana</s> ¦ <lex>m.</lex> N. of a prince\n", idx.ReadBody(e));
        Assert.AreEqual("2", e.LNum);
        Assert.AreEqual("a-kampana", e.K2);
        Assert.AreEqual("1,1", e.Pc);
    }

    [TestMethod]
    public void AccentedK1IsSearchableWithoutAccent()
    {
        using var idx = _fx.Build(out var codes);
        var e = idx.Lookup("kfzRa", "", codes, exact: true).Single();
        Assert.AreEqual("1", e.Hom);
    }

    [TestMethod]
    public void LookupRespectsDictionarySelection()
    {
        using var idx = _fx.Build(out _);
        Assert.HasCount(0, idx.Lookup("kftvA", "", ["skd"], false));
        Assert.HasCount(1, idx.Lookup("kftvA", "", ["mw", "skd"], false));
    }

    [TestMethod]
    public void RebuildingOneDictionaryKeepsTheOthers()
    {
        using var idx = _fx.Build(out var codes);
        _fx.Write("skd", "<L>1<pc>1<k1>devaH<k2>devaH\ndevaH¦, puM\n<LEND>\n<L>2<pc>1<k1>naraH<k2>naraH\nnaraH¦\n<LEND>");
        idx.Build(idx.Stale(codes), log: null);
        Assert.HasCount(0, idx.Stale(codes));
        Assert.HasCount(1, idx.Lookup("nara", "", codes, false));
        Assert.HasCount(1, idx.Lookup("kftvA", "", codes, false));
        Assert.AreEqual(2L, idx.Counts()["skd"]);
    }

    [TestMethod]
    public void ReopeningTheIndexKeepsIt()
    {
        List<string> codes;
        using (var idx = _fx.Build(out codes)) { }
        using var again = new DictIndex(_fx.IndexPath, _fx.DataDir);
        Assert.HasCount(0, again.Stale(codes));
        Assert.HasCount(1, again.Lookup("kftvA", "", codes, false));
    }

    [TestMethod]
    public void SuggestionsAreEmptyForNonsenseAndRespectN()
    {
        using var idx = _fx.Build(out var codes);
        Assert.HasCount(0, idx.Suggest("XXXXXXXXXXXX", "", codes, 5));
        Assert.HasCount(0, idx.Suggest("kftvA", "", codes, 0));
        Assert.IsLessThanOrEqualTo(1, idx.Suggest("akampanaa", "", codes, 1).Count);
    }

    [TestMethod]
    public void SuggestsEnglishHeadwords()
    {
        using var idx = _fx.Build(out var codes);
        var s = idx.Suggest(Translit.ToSlp1("abel", "hk"), "abel", codes, 5);
        Assert.IsTrue(s.Any(h => h.Key == "able" && h.Kind == DictIndex.KindEnglish));
    }

    [TestMethod]
    [DataRow("kitten", "sitting", 3)]
    [DataRow("", "abc", 3)]
    [DataRow("abc", "abc", 0)]
    [DataRow("flaw", "lawn", 2)]
    [DataRow("abel", "able", 1)]     // adjacent transposition is one edit
    [DataRow("ca", "abc", 3)]        // optimal string alignment (no substring edited twice)
    public void Levenshtein(string a, string b, int d) => Assert.AreEqual(d, DictIndex.Levenshtein(a, b, 10));

    [TestMethod]
    public void LevenshteinStopsEarly() => Assert.AreEqual(2, DictIndex.Levenshtein("aaaaaaaa", "bbbbbbbb", 1));

    [TestMethod]
    public void MissingDataDirectoryHasNoDictionaries() =>
        Assert.HasCount(0, DictIndex.AvailableDicts(Path.Combine(_fx.Root, "nope")));
}
