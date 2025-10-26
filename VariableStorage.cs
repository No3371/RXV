using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace RXV
{
    /// <summary>
    /// High-performance thread-safe storage for expression variables, delegates, and nested expressions.
    /// Uses ConcurrentDictionary for lock-free reads and efficient writes.
    /// </summary>
    internal sealed class VariableStorage
    {
        private readonly ConcurrentDictionary<string, double> _variables;
        private readonly ConcurrentDictionary<string, Func<double>> _delegates;
        private readonly ConcurrentDictionary<string, string> _expressions;
        private readonly ConcurrentDictionary<string, (double value, ulong version)> _expressions_cache;
        private ulong _writeVersion;

        public VariableStorage()
        {
            _variables = new ConcurrentDictionary<string, double>();
            _delegates = new ConcurrentDictionary<string, Func<double>>();
            _expressions = new ConcurrentDictionary<string, string>();
            _expressions_cache = new ConcurrentDictionary<string, (double, ulong)>();
            _writeVersion = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetVariable(string name, double value)
        {
            _variables[name] = value;
            _delegates.TryRemove(name, out _);
            _expressions.TryRemove(name, out _);
            _expressions_cache.TryRemove(name, out _);
            Interlocked.Increment(ref _writeVersion);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetDelegate(string name, Func<double> func)
        {
            _delegates[name] = func;
            _variables.TryRemove(name, out _);
            _expressions.TryRemove(name, out _);
            _expressions_cache.TryRemove(name, out _);
            Interlocked.Increment(ref _writeVersion);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetExpression(string name, string expression)
        {
            _expressions[name] = expression;
            _variables.TryRemove(name, out _);
            _delegates.TryRemove(name, out _);
            _expressions_cache.TryRemove(name, out _);
            Interlocked.Increment(ref _writeVersion);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Remove(string name)
        {
            _variables.TryRemove(name, out _);
            _delegates.TryRemove(name, out _);
            _expressions.TryRemove(name, out _);
            _expressions_cache.TryRemove(name, out _);
            Interlocked.Increment(ref _writeVersion);
        }

        public void Clear()
        {
            _variables.Clear();
            _delegates.Clear();
            _expressions.Clear();
            _expressions_cache.Clear();
            Interlocked.Increment(ref _writeVersion);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetVariable(string name, out double value) => _variables.TryGetValue(name, out value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetDelegate(string name, out Func<double> func) => _delegates.TryGetValue(name, out func);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetExpression(string name, out string expression) => _expressions.TryGetValue(name, out expression);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetCachedExpressionValue(string name, out double value)
        {
            if (_expressions_cache.TryGetValue(name, out var pair) && pair.version == Interlocked.Read(ref _writeVersion))
            {
                value = pair.value;
                return true;
            }
            value = 0;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void CacheExpressionValue(string name, double value)
        {
            _expressions_cache[name] = (value, Interlocked.Read(ref _writeVersion));
        }

        public IReadOnlyDictionary<string, double> GetVariablesSnapshot() => 
            new Dictionary<string, double>(_variables);

        public IReadOnlyDictionary<string, Func<double>> GetDelegatesSnapshot() => 
            new Dictionary<string, Func<double>>(_delegates);

        public IReadOnlyDictionary<string, string> GetExpressionsSnapshot() => 
            new Dictionary<string, string>(_expressions);
    }

    #endregion
}