using SanskritDictionaries;

namespace SanskritDictionaries.Tests;

[TestClass]
public sealed class AbbreviationTests
{
    [TestMethod]
    public void EmbeddedTablesAreAvailable()
    {
        var codes = AbbrTable.Available();
        foreach (var c in new[] { "mw", "ap90", "pw", "pwg", "md", "cae", "bhs", "sch" })
            CollectionAssert.Contains(codes, c);
        Assert.IsTrue(AbbrTable.For("skd").IsEmpty);
    }

    [TestMethod]
    [DataRow("mw", "ind.p.", "indeclinable participle")]
    [DataRow("mw", "m.", "masculine gender")]
    [DataRow("ap90", "a.", "Adjective")]
    [DataRow("pw", "N. pr.", "Nomen proprium - proper noun")]
    public void ExpandsAbbreviations(string dict, string abbr, string expected) =>
        Assert.AreEqual(expected, AbbrTable.For(dict).ExpandAbbreviation(abbr));

    [TestMethod]
    public void ExpandsMultiPartAbbreviationPartByPart() =>
        Assert.AreEqual("masculine gender; neuter gender", AbbrTable.For("mw").ExpandAbbreviation("m. n."));

    [TestMethod]
    public void UnknownAbbreviationGivesNull()
    {
        Assert.IsNull(AbbrTable.For("mw").ExpandAbbreviation("zzz."));
        Assert.IsNull(AbbrTable.For("mw").ExpandAbbreviation(""));
    }

    [TestMethod]
    public void ExpandsLiterarySourceByLongestPrefix()
    {
        var mw = AbbrTable.For("mw");
        Assert.AreEqual(("MBh.", "Mahābhārata"), mw.ExpandSource("MBh. iii, 24"));
        Assert.AreEqual("Ṛg-veda", mw.ExpandSource("RV.")?.Expansion);
        Assert.IsNull(mw.ExpandSource("Qwerty 1, 2"));
    }

    [TestMethod]
    public void SourcePrefixMustEndAtWordBoundary()
    {
        var t = Load(sources: "AV.\tAtharvaveda\nA\tShould not match inside a word\n");
        Assert.IsNull(t.ExpandSource("Abc"));
        Assert.AreEqual("Atharvaveda", t.ExpandSource("AV. 1, 2")?.Expansion);
    }

    [TestMethod]
    public void ParsesTableFormats()
    {
        var t = Load(
            abbreviations: "; comment\nf.\t<id>f.</id> <disp>feminine</disp> <count>lex,1</count>\n&amp;c.\t<id>&amp;c.</id> <disp>Et cetera.&#13;&#10; more</disp>\nx.\t<disp>? - ?</disp>\n",
            sources: "01:02\tĀcār.\tĀcāranirṇaya\tTitle\nBh.\tBhartṛhari\n");
        Assert.AreEqual("feminine", t.ExpandAbbreviation("f."));
        Assert.AreEqual("Et cetera. more", t.ExpandAbbreviation("&c."));
        Assert.IsNull(t.ExpandAbbreviation("x."));
        Assert.AreEqual("Ācāranirṇaya", t.ExpandSource("Ācār. 5")?.Expansion);
        Assert.AreEqual("Bhartṛhari", t.ExpandSource("Bh.")?.Expansion);
    }

    [TestMethod]
    public void EmbeddedTablesHaveNoBom()
    {
        var asm = typeof(AbbrTable).Assembly;
        foreach (var name in asm.GetManifestResourceNames().Where(n => n.StartsWith("Abbreviations/")))
        {
            using var s = asm.GetManifestResourceStream(name)!;
            var head = new byte[3];
            s.ReadExactly(head);
            Assert.IsFalse(head is [0xEF, 0xBB, 0xBF], name);
        }
    }

    static AbbrTable Load(string abbreviations = "", string sources = "") =>
        AbbrTable.FromText("test", abbreviations, sources);
}
