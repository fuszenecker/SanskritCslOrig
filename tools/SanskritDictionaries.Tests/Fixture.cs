using System.Text;
using SanskritDictionaries;

namespace SanskritDictionaries.Tests;

/// <summary>A tiny fake csl-orig v02 tree in a temp directory (tests never depend on ../v02,
/// except RealDataTests).</summary>
public sealed class Fixture : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("sd-test-").FullName;
    public string DataDir => Path.Combine(Root, "v02");
    public string IndexPath => Path.Combine(Root, "cache", "index.sqlite");

    public Fixture()
    {
        Write("mw", """
            <L>1<pc>1,1<k1>kftvA<k2>kftvA
            <s>kftvA</s> ¦ <lex>ind.p.</lex> having done, <ls>MBh. iii, 24</ls>
            <LEND>
            <L>2<pc>1,1<k1>akampana<k2>a-kampana
            <s>a-kampana</s> ¦ <lex>m.</lex> N. of a prince
            <LEND>
            <L>3<pc>1,1<k1>akampita<k2>a-kampita
            {{Lbody=2}}
            <LEND>
            <L>4<pc>1,2<k1>kfzRa<k2>kfzRa/<h>1
            <hom>1.</hom> <s>kfzRa/</s> ¦ <lex>mf(<s>A</s>)n.</lex> black
            <LEND>
            """);
        Write("skd", """
            <L>1<pc>1<k1>devaH<k2>devaH
            devaH¦, puM, devatA .
            <LEND>
            """);
        Write("ae", """
            <L>1<pc>001<k1>able<k2>able
            {@Able@}¦, <s>samarTa</s>.
            <LEND>
            """);
        Write("abch", """
            <L>1<pc>7
            <info kvvv="<s>x</s>"/>
            <eid>341<syns><s>svarga-puM,nAka-puM</s>
            <LEND>
            """);
    }

    public void Write(string code, string text)
    {
        Directory.CreateDirectory(Path.Combine(DataDir, code));
        File.WriteAllText(DictIndex.SourcePath(DataDir, code), text + "\n", new UTF8Encoding(false));
    }

    public DictIndex Build(out List<string> codes)
    {
        codes = Dicts.Order(DictIndex.AvailableDicts(DataDir));
        var idx = new DictIndex(IndexPath, DataDir);
        idx.Build(idx.Stale(codes), log: null);
        return idx;
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(Root, recursive: true);
    }
}
