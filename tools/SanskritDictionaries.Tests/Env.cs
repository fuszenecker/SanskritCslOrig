namespace SanskritDictionaries.Tests;

/// <summary>Sets environment variables for the scope of a test and restores them afterwards.
/// Every DS_* variable, NO_COLOR and PAGER is cleared first, so the developer's own
/// configuration can never leak into a test.</summary>
public sealed class Env : IDisposable
{
    readonly Dictionary<string, string?> _saved = [];

    public Env(params (string Name, string? Value)[] vars)
    {
        var names = Environment.GetEnvironmentVariables().Keys.Cast<string>()
            .Where(k => k.StartsWith("DS_") || k is "NO_COLOR" or "PAGER");
        foreach (var n in names.ToList()) Set(n, null);
        foreach (var (n, v) in vars) Set(n, v);
    }

    public void Set(string name, string? value)
    {
        _saved.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }

    public void Dispose()
    {
        foreach (var (n, v) in _saved) Environment.SetEnvironmentVariable(n, v);
    }
}
