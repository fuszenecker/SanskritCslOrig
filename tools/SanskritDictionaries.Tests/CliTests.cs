using System.Text;
using SanskritDictionaries;

namespace SanskritDictionaries.Tests;

/// <summary>End-to-end: Program.Main against the fixture dictionaries, capturing stdout/stderr.</summary>
[TestClass]
public sealed class CliTests
{
    Fixture _fx = null!;

    [TestInitialize]
    public void Setup() => _fx = new Fixture();

    [TestCleanup]
    public void Cleanup() => _fx.Dispose();

    (int Exit, string Out, string Err) Run(params string[] args) => RunWith([], args);

    (int Exit, string Out, string Err) RunWith((string, string?)[] extraEnv, params string[] args)
    {
        using var env = new Env([("DS_CONFIG", Path.Combine(_fx.Root, "no-config.json")),
                                 ("DS_DATA_DIR", _fx.DataDir), ("DS_INDEX", _fx.IndexPath), .. extraEnv]);
        var (oldOut, oldErr) = (Console.Out, Console.Error);
        var (o, e) = (new StringWriter(), new StringWriter());
        Console.SetOut(o);
        Console.SetError(e);
        try
        {
            return (Program.Main(args), o.ToString(), e.ToString());
        }
        finally
        {
            Console.SetOut(oldOut);
            Console.SetError(oldErr);
        }
    }

    [TestMethod]
    public void SearchFindsEntryAndBuildsIndexOnFirstUse()
    {
        var (exit, output, err) = Run("kRtvA", "--no-color");
        Assert.AreEqual(0, exit, err);
        StringAssert.Contains(err, "indexing mw");
        StringAssert.Contains(output, "mw · Monier-Williams");
        StringAssert.Contains(output, "kṛtvā");
        StringAssert.Contains(output, "having done");
        StringAssert.Contains(output, "[L1, p. 1,1]");
        Assert.IsFalse(output.Contains('\x1b'));
    }

    [TestMethod]
    public void SecondRunDoesNotReindex()
    {
        Run("kRtvA");
        var (_, _, err) = Run("kRtvA");
        Assert.IsFalse(err.Contains("indexing"), err);
    }

    [TestMethod]
    public void ExplicitSearchCommandWorksToo() => Assert.AreEqual(0, Run("search", "kRtvA").Exit);

    [TestMethod]
    public void ColourIsOnByDefault()
    {
        var (_, output, _) = Run("kRtvA");
        StringAssert.Contains(output, "\x1b[");
    }

    [TestMethod]
    public void NoColorEnvironmentTurnsColourOff() =>
        Assert.IsFalse(RunWith([("NO_COLOR", "1")], "kRtvA").Out.Contains('\x1b'));

    [TestMethod]
    public void ExplicitColorFlagBeatsNoColorEnv() =>
        StringAssert.Contains(RunWith([("NO_COLOR", "1")], "kRtvA", "--color", "always").Out, "\x1b[");

    [TestMethod]
    [DataRow("kftvA", "slp1")]
    [DataRow("kRRitvA", "itrans")]
    [DataRow("kṛtvā", "hk")]      // IAST auto-detected despite -i hk
    [DataRow("कृत्वा", "hk")]      // Devanagari auto-detected
    public void InputSchemes(string query, string scheme) =>
        StringAssert.Contains(Run(query, "-i", scheme, "--no-color").Out, "having done");

    [TestMethod]
    [DataRow("hk", "kRtvA")]
    [DataRow("slp1", "kftvA")]
    [DataRow("itrans", "kRRitvA")]
    [DataRow("deva", "कृत्वा")]
    public void OutputSchemes(string scheme, string expected) =>
        StringAssert.Contains(Run("kRtvA", "-o", scheme, "--no-color").Out, expected);

    [TestMethod]
    public void NotFoundPrintsSuggestionsAndExitsOne()
    {
        var (exit, output, err) = Run("krtva", "--no-color");
        Assert.AreEqual(1, exit);
        StringAssert.Contains(err, "no entry for 'krtva'");
        StringAssert.Contains(output, "Did you mean:");
        StringAssert.Contains(output, "kṛtvā");
    }

    [TestMethod]
    public void WildcardListsHeadwords()
    {
        var (exit, output, _) = Run("akam*", "--no-color");
        Assert.AreEqual(0, exit);
        StringAssert.Contains(output, "2 headword(s)");
        StringAssert.Contains(output, "akampana");
        StringAssert.Contains(output, "akampita");
    }

    [TestMethod]
    public void WildcardWithoutMatchExitsOne() => Assert.AreEqual(1, Run("qqq*").Exit);

    [TestMethod]
    public void ListModeShowsDictionaries()
    {
        var (_, output, _) = Run("deva", "-l", "--no-color");
        StringAssert.Contains(output, "skd");
    }

    [TestMethod]
    public void ExactDisablesNormalisation()
    {
        Assert.AreEqual(0, Run("deva").Exit);
        Assert.AreEqual(1, Run("deva", "--exact", "-n", "0").Exit);
    }

    [TestMethod]
    public void AlternateHeadwordShowsTargetText()
    {
        var (_, output, _) = Run("akampita", "--no-color");
        StringAssert.Contains(output, "N. of a prince");
        StringAssert.Contains(output, "→ a-kampana");
        Assert.IsFalse(output.Contains("Lbody"));
    }

    [TestMethod]
    public void ExpandExplainsAbbreviationsAndSources()
    {
        var (_, output, _) = Run("kRtvA", "-x", "--no-color");
        StringAssert.Contains(output, "ind.p. ⟨indeclinable participle⟩");
        StringAssert.Contains(output, "⟨Mahābhārata⟩");
        Assert.IsFalse(Run("kRtvA", "--no-color").Out.Contains('⟨'));
    }

    [TestMethod]
    public void DictionaryFilter()
    {
        Assert.AreEqual(1, Run("kRtvA", "-d", "skd", "-n", "0").Exit);
        Assert.AreEqual(0, Run("kRtvA", "-d", "skd", "-d", "mw").Exit);
    }

    [TestMethod]
    public void UnknownDictionaryIsUsageError()
    {
        var (exit, _, err) = Run("kRtvA", "-d", "nope");
        Assert.AreEqual(2, exit);
        StringAssert.Contains(err, "unknown dictionary: nope");
    }

    [TestMethod]
    public void EnglishDictionary() =>
        StringAssert.Contains(Run("Able", "-d", "ae", "-o", "hk", "--no-color").Out, "samartha");

    [TestMethod]
    public void UnknownOptionIsUsageError()
    {
        var (exit, _, err) = Run("kRtvA", "--frobnicate");
        Assert.AreEqual(2, exit);
        StringAssert.Contains(err, "unknown option --frobnicate");
    }

    [TestMethod]
    public void BadSchemeIsConfigError()
    {
        var (exit, _, err) = Run("kRtvA", "-o", "klingon");
        Assert.AreEqual(2, exit);
        StringAssert.Contains(err, "unknown scheme");
    }

    [TestMethod]
    public void HelpAndVersion()
    {
        StringAssert.Contains(Run("--help").Out, "Usage:");
        StringAssert.Contains(Run().Out, "Usage:");
        StringAssert.StartsWith(Run("--version").Out, "ds ");
    }

    [TestMethod]
    public void IndexCommand()
    {
        var (exit, output, _) = Run("index");
        Assert.AreEqual(0, exit);
        StringAssert.Contains(output, "up to date (4 dictionaries, 7 entries)");
        var (exit2, _, err2) = Run("index", "--rebuild");
        Assert.AreEqual(0, exit2);
        StringAssert.Contains(err2, "indexing");
    }

    [TestMethod]
    public void DictsCommand()
    {
        Run("index");
        var (exit, output, _) = Run("dicts");
        Assert.AreEqual(0, exit);
        StringAssert.Contains(output, "* mw");
        StringAssert.Contains(output, "English headwords");
        StringAssert.Contains(output, "synonym kosha");
    }

    [TestMethod]
    public void TranslitCommand()
    {
        Assert.AreEqual("कृष्ण", Run("translit", "kRSNa", "-o", "deva").Out.Trim());
        Assert.AreEqual("kfzRa", Run("translit", "kṛṣṇa", "-o", "slp1").Out.Trim());
    }

    [TestMethod]
    public void AbbrCommand()
    {
        var (exit, output, _) = Run("abbr", "mw", "ind.p.", "MBh.", "--no-color");
        Assert.AreEqual(0, exit);
        StringAssert.Contains(output, "indeclinable participle");
        StringAssert.Contains(output, "Mahābhārata");
        Assert.AreEqual(1, Run("abbr", "mw", "zzz.").Exit);
        Assert.AreEqual(1, Run("abbr", "skd").Exit);
        StringAssert.Contains(Run("abbr", "mw", "--no-color").Out, "literary sources");
    }

    [TestMethod]
    public void ConfigCommandShowsEffectiveValues()
    {
        var (exit, output, _) = Run("config", "-o", "deva");
        Assert.AreEqual(0, exit);
        StringAssert.Contains(output, "output      = deva");
        StringAssert.Contains(output, $"data_dir    = {_fx.DataDir}");
    }

    [TestMethod]
    public void ConfigInitWritesTemplateWithDataDirOnce()
    {
        var home = Path.Combine(_fx.Root, "xdg");
        (string, string?)[] env = [("XDG_CONFIG_HOME", home)];
        var (exit, output, err) = RunWith(env, "config", "--init", "--data-dir", _fx.DataDir);
        Assert.AreEqual(0, exit, err);
        var path = output.Trim()["ds: wrote ".Length..];
        Assert.AreEqual(Path.Combine(home, "ds", "config.json"), path);   // never the real ~/.config
        try
        {
            var text = File.ReadAllText(path);
            StringAssert.Contains(text, $"\"data_dir\": {System.Text.Json.JsonSerializer.Serialize(_fx.DataDir)}");
            var bytes = File.ReadAllBytes(path);
            Assert.IsFalse(bytes is [0xEF, 0xBB, 0xBF, ..], "config must be written without BOM");
            Assert.AreEqual(1, RunWith(env, "config", "--init").Exit);   // never overwrites
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void MissingDataDirIsUsageError()
    {
        var (exit, _, err) = RunWith([("DS_DATA_DIR", Path.Combine(_fx.Root, "nothing"))], "kRtvA");
        Assert.AreEqual(2, exit);
        StringAssert.Contains(err, "no dictionaries found");
    }
}
