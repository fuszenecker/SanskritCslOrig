using SanskritDictionaries;

namespace SanskritDictionaries.Tests;

[TestClass]
public sealed class RendererTests
{
    static readonly Renderer Plain = new("iast", color: false, width: 200);

    [TestMethod]
    public void TransliteratesSanskritSpansOnly() =>
        Assert.AreEqual("    akaṃpita a. Unshaken.",
            Plain.Body("ap90", "{#akaMpita#}¦ {%<ab>a.</ab>%} Unshaken.\n"));

    [TestMethod]
    public void AppliesInlineCorrections() =>
        Assert.AreEqual("    akaṃpana Not shaking.",
            Plain.Body("ap90", "{{{#akampana#}->{#akaMpana#}||20151125||https://x|note}}¦ Not shaking.\n"));

    [TestMethod]
    public void JoinsWordsHyphenatedAcrossLines() =>
        Assert.AreEqual("    kamparahite", Plain.Body("skd", "kampa-\nrahite\n"));

    [TestMethod]
    public void WholeBodySanskritDictionaryIsTransliterated() =>
        Assert.AreEqual("    akarā, strī", Plain.Body("skd", "akarA¦, strI\n"));

    [TestMethod]
    public void DropsMetadataWithNestedMarkup() =>
        Assert.AreEqual("    svarga-puṃ",
            Plain.Body("abch", "<info kvvv=\"<s>devakARqaH</s>\"/>\n<eid>341<syns><s>svarga-puM</s>\n"));

    [TestMethod]
    public void DivStartsNewParagraph() =>
        Assert.AreEqual("    one\n    two", Plain.Body("pw", "one <div n=\"1\">two\n"));

    [TestMethod]
    public void WrapsByVisibleWidth()
    {
        var r = new Renderer("iast", color: true, width: 30);
        foreach (var line in r.Body("mw", string.Join(' ', Enumerable.Repeat("<s>kfzRa</s>", 20))).Split('\n'))
            Assert.IsLessThanOrEqualTo(30, Renderer.VisibleLength(line));
    }

    [TestMethod]
    public void AppliesNestedCorrectionsInnermostFirst() =>
        Assert.AreEqual("    x <ls>B</ls>-free",
            Preprocessed("x {{old-><ls>{{A->B||2016|who|url|}}</ls>}}-free"));

    [TestMethod]
    public void ToleratesUnterminatedCorrections()
    {
        // lrv: closing braces missing, metadata runs into the closing #}
        Assert.AreEqual("    kāṣṭhīlā f.", Plain.Body("lrv", "{#{{kAzWIla->kAzWIlA||20260722|S. R.|https://x/314|#}¦ {%f.%}\n"));
        // pw: outer correction never closed, inner one is
        Assert.AreEqual("    Sprüche MĀN. ŚR. 11,2,1. MĀN.GṚHY.1,4.",
            Plain.Body("pw", "Sprüche {{MĀN.ŚR.11,2,1.GṚHY.-><ls>MĀN. ŚR. 11,2,1</ls>. <ls>{{GṚHY.1,4.->MĀN.GṚHY.1,4.||2016|J.|url|Inferred}}</ls>\n"));
    }

    [TestMethod]
    [DataRow("{{Lbody=6110.002}}", "6110.002")]
    [DataRow("{{Lbody-6110.002}}", "6110.002")]
    [DataRow("{{Lbody=11789.003}", "11789.003")]
    [DataRow("{{27329.096}}", "27329.096")]
    public void RecognisesAlternateHeadwordVariants(string marker, string lnum)
    {
        Assert.AreEqual(lnum, Renderer.LBodyRe().Match(marker).Groups[1].Value);
        Assert.AreEqual("", Plain.Body("ap", marker + "\n"));
    }

    [TestMethod]
    public void CorrectionWithNumbersIsNotAnAlternateHeadword() =>
        Assert.IsFalse(Renderer.LBodyRe().IsMatch("{{12->13||2020|||}}"));

    static string Preprocessed(string body) => "    " + Renderer.Preprocess(body);
}
