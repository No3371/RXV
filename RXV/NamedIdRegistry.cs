using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

/// <summary>
/// Append-Only, Runtime-Consistent named uints.
/// </summary>
public partial class NamedIdRegistry
{
    const char ScopeDelimiter = '/';
    public string Id { get; private set;}
    public int Nonce { get => count; }
    ConcurrentDictionary<string, int> registered;
    int count;

    public NamedIdRegistry(string name)
    {
        Id = name;
        this.registered = registered = new ConcurrentDictionary<string, int>();
        this.count = 0;
    }

    public bool IsRegistered(string key) => registered.ContainsKey(key);
    
    public bool TryGet(string key, out int id)
    {
        if (registered.TryGetValue(key, out id))
        {
            return true;
        }
        else
        {
            id = default;
            return false;
        }
    }

    // This is slow.
    public bool TryGetName(int id, out string name)
    {
        foreach (var kvp in registered)
        {
            if (kvp.Value == id)
            {
                name = kvp.Key;
                return true;
            }
        }
        name = null;
        return false;
    }

    public bool TryGet(string key, out RefId id)
    {
        if (registered.TryGetValue(key, out var u))
        {
            id = new RefId(this, key, u);
            return true;
        }
        else
        {
            id = default;
            return false;
        }
    }
    public RefId Get (string key)
    {
        if (!this.registered.TryGetValue(key, out var id))
            throw new ArgumentException($"NamedIdRegistry[{this.Id}]: trying to get ${key} which is not registered");

        return new RefId(this, key, id);
    }

    public RefId GetOrRegister (string key)
    {
        if (registered.TryGetValue(key, out var id))
            return new RefId(this, key, id);

        id = Register(key);
        key = string.Intern(key);
        return new RefId(this, key, id);
    }

    public int Register (string key)
    {
        var i = Interlocked.Increment(ref count);
        try
        {
            this.registered.TryAdd(key, i);
            string.Intern(key);
        }
        catch (Exception ex)
        {
            throw new Exception(string.Format("NamedIdRegistry[{0}]: failed to register {1}", Id, key), ex);
        }
            
        return i;
    }

    /// <summary>
    /// User can try to register a specific Id, but it will shift the internal counter and results in unused ids (skipped memory).
    /// </summary>
    /// <exception cref="Exception">An exception will be thrown if the id is already registered.</exception>
    public void RegisterSpecific (string key, int id)
    {
        try
        {
            this.registered.TryAdd(key, id);
            string.Intern(key);
        }
        catch (Exception ex)
        {
            throw new Exception(string.Format("NamedIdRegistry[{0}]: failed to register {1} as #{2}", Id, key, id), ex);
        }

        if (id >= count)
            count = id+1;
    }
}
