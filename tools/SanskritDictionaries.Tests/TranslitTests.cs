using SanskritDictionaries;

namespace SanskritDictionaries.Tests;

[TestClass]
public sealed class TranslitTests
{
    [TestMethod]
    [DataRow("kRtvA", "hk", "kftvA")]
    [DataRow("kRSNa", "hk", "kfzRa")]
    [DataRow("jJAna", "hk", "jYAna")]
    [DataRow("aiśvarya", "iast", "ESvarya")]
    [DataRow("Kṛṣṇa", "iast", "kfzRa")]
    [DataRow("kRRiShNa", "itrans", "kfzRa")]
    [DataRow("j~nAna", "itrans", "jYAna")]
    [DataRow("kRtvA", "slp1", "kRtvA")]
    [DataRow("कृत्वा", "deva", "kftvA")]
    [DataRow("संस्कृतम्", "deva", "saMskftam")]
    public void ToSlp1(string input, string scheme, string expected) =>
        Assert.AreEqual(expected, Translit.ToSlp1(input, scheme));

    [TestMethod]
    [DataRow("kftvA", "hk", "kRtvA")]
    [DataRow("kftvA", "iast", "kṛtvā")]
    [DataRow("kftvA", "itrans", "kRRitvA")]
    [DataRow("kftvA", "deva", "कृत्वा")]
    [DataRow("SivaH", "deva", "शिवः")]
    [DataRow("rAmaH .. 1 ..", "deva", "रामः ॥ 1 ॥")]
    public void FromSlp1(string slp1, string scheme, string expected) =>
        Assert.AreEqual(expected, Translit.FromSlp1(slp1, scheme));

    [TestMethod]
    public void RoundTripsThroughEveryScheme()
    {
        const string text = "aTa yogAnuSAsanam saMskftaM kfzRaH jYAnaM BagavadgItA DarmakzetrE";
        foreach (var scheme in Translit.Schemes)
            Assert.AreEqual(text, Translit.ToSlp1(Translit.FromSlp1(text, scheme), scheme), scheme);
    }

    [TestMethod]
    public void DetectsNonAsciiSchemes()
    {
        Assert.AreEqual("deva", Translit.DetectScheme("देव", "hk"));
        Assert.AreEqual("iast", Translit.DetectScheme("kṛtvā", "hk"));
        Assert.AreEqual("hk", Translit.DetectScheme("kRtvA", "hk"));
    }

    [TestMethod]
    public void NormKeyUnifiesAnusvaraAndFinalVisarga()
    {
        Assert.AreEqual(Translit.NormKey("akaMpana"), Translit.NormKey("akampana"));
        Assert.AreEqual(Translit.NormKey("deva"), Translit.NormKey("devaH"));
        Assert.AreEqual("aMsaDrI", Translit.NormKey("aMsaDrI/"));
    }

    [TestMethod]
    public void LooseKeyIgnoresLengthAndAspiration() =>
        Assert.AreEqual(Translit.LooseKey("krtva"), Translit.LooseKey("kftvA"));
}
