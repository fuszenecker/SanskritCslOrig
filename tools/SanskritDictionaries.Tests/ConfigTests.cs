using SanskritDictionaries;

namespace SanskritDictionaries.Tests;

[TestClass]
public sealed class ConfigTests
{
    string _dir = "";

    [TestInitialize]
    public void Setup() => _dir = Directory.CreateTempSubdirectory("sd-cfg-").FullName;

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_dir, true);

    string WriteConfig(string json)
    {
        var p = Path.Combine(_dir, "config.json");
        File.WriteAllText(p, json);
        return p;
    }

    [TestMethod]
    public void DefaultsWithoutConfigFile()
    {
        using var env = new Env(("DS_CONFIG", Path.Combine(_dir, "missing.json")));
        var c = Config.Load();
        Assert.AreEqual("hk", c.Input);
        Assert.AreEqual("iast", c.Output);
        Assert.IsNull(c.Dicts);
        Assert.AreEqual("always", c.Color);
        Assert.IsTrue(c.AutoIndex);
        Assert.IsFalse(c.Expand);
        Assert.HasCount(0, c.Sources);
    }

    [TestMethod]
    public void ReadsJsonWithCommentsAndTrailingCommas()
    {
        var p = WriteConfig("""
            // comment
            {
              "input": "SLP1",       // case-insensitive
              "output": "deva",
              "dicts": ["mw", "ap90"],
              "auto_index": false,
              "width": 72,
              "expand": true,
              "data_dir": "~/somewhere",
            }
            """);
        using var env = new Env(("DS_CONFIG", p));
        var c = Config.Load();
        c.Validate();
        Assert.AreEqual("slp1", c.Input);
        Assert.AreEqual("deva", c.Output);
        CollectionAssert.AreEqual(new[] { "mw", "ap90" }, c.Dicts);
        Assert.IsFalse(c.AutoIndex);
        Assert.AreEqual(72, c.Width);
        Assert.IsTrue(c.Expand);
        Assert.IsFalse(c.DataDir.StartsWith('~'));
        CollectionAssert.Contains(c.Sources, p);
    }

    [TestMethod]
    public void DictsAllMeansEverything()
    {
        using var env = new Env(("DS_CONFIG", WriteConfig("""{ "dicts": "all" }""")));
        Assert.IsNull(Config.Load().Dicts);
    }

    [TestMethod]
    public void EnvironmentOverridesFile()
    {
        using var env = new Env(("DS_CONFIG", WriteConfig("""{ "input": "itrans", "dicts": "mw" }""")),
                                ("DS_INPUT", "iast"), ("DS_DICTS", "pw, cae"));
        var c = Config.Load();
        Assert.AreEqual("iast", c.Input);
        CollectionAssert.AreEqual(new[] { "pw", "cae" }, c.Dicts);
        CollectionAssert.Contains(c.Sources, "$DS_INPUT");
    }

    [TestMethod]
    public void UnknownKeyIsAnError()
    {
        using var env = new Env(("DS_CONFIG", WriteConfig("""{ "inptu": "hk" }""")));
        Assert.ThrowsExactly<ConfigException>(() => Config.Load());
    }

    [TestMethod]
    public void BadNumberIsAConfigError()
    {
        using var env = new Env(("DS_CONFIG", WriteConfig("""{ "width": "wide" }""")));
        Assert.ThrowsExactly<ConfigException>(() => Config.Load());
    }

    [TestMethod]
    [DataRow("input", "klingon")]
    [DataRow("output", "morse")]
    [DataRow("color", "sometimes")]
    public void ValidateRejectsBadValues(string key, string value)
    {
        using var env = new Env(("DS_CONFIG", Path.Combine(_dir, "missing.json")));
        var c = Config.Load();
        c.Set(key, value);
        Assert.ThrowsExactly<ConfigException>(c.Validate);
    }

    [TestMethod]
    public void TemplateIsValidConfig()
    {
        using var env = new Env(("DS_CONFIG", WriteConfig(Config.Template)));
        var c = Config.Load();
        c.Validate();
        Assert.AreEqual("hk", c.Input);
    }
}
