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
}
