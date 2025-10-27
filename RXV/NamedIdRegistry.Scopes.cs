using System.Collections.Generic;

public partial class NamedIdRegistry
{
    List<NamedIdRegistry> Scopes { get; } = new List<NamedIdRegistry>();
    public string ExtractScope(string key)
    {
        var delimiterIdx = key.IndexOf(ScopeDelimiter);
        if (delimiterIdx == -1)
            return null;

        var subId = key.Substring(0, delimiterIdx);
        return string.Intern(subId);
    }

    public NamedIdRegistry ResolveRegistry(string key)
    {
        string? scope = ExtractScope(key);
        if (scope == null)
            return this;

        if (!registered.TryGetValue(scope, out var id))
            return null;
        return Scopes[id];
    }
}
