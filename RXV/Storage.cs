using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace RXV
{
    public delegate double DelegateFunction();
    /// <summary>
    /// High-performance thread-safe storage for expression variables, delegates, and nested expressions.
    /// Uses int keys for internal storage with ConcurrentDictionary for lock-free reads and efficient writes.
    /// </summary>
    internal sealed class Storage
    {
        private readonly ConcurrentDictionary<int, double> _variables;
        private readonly ConcurrentDictionary<int, DelegateFunction> _delegates;
        private readonly ConcurrentDictionary<int, CompiledExpression> _expressions;
        private readonly ConcurrentDictionary<int, (double value, ulong version)> _expressions_cache;
        private ulong _writeVersion;

        public Storage()
        {
            _variables = new ConcurrentDictionary<int, double>();
            _delegates = new ConcurrentDictionary<int, DelegateFunction>();
            _expressions = new ConcurrentDictionary<int, CompiledExpression>();
            _expressions_cache = new ConcurrentDictionary<int, (double, ulong)>();
            _writeVersion = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetVariable(int id, double value)
        {
            _variables[id] = value;
            _delegates.TryRemove(id, out _);
            _expressions.TryRemove(id, out _);
            _expressions_cache.TryRemove(id, out _);
            Interlocked.Increment(ref _writeVersion);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetDelegate(int id, DelegateFunction func)
        {
            _delegates[id] = func;
            _variables.TryRemove(id, out _);
            _expressions.TryRemove(id, out _);
            _expressions_cache.TryRemove(id, out _);
            Interlocked.Increment(ref _writeVersion);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetExpression(int id, CompiledExpression compiledExpression)
        {
            _expressions[id] = compiledExpression;
            _variables.TryRemove(id, out _);
            _delegates.TryRemove(id, out _);
            _expressions_cache.TryRemove(id, out _);
            Interlocked.Increment(ref _writeVersion);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Remove(int id)
        {
            _variables.TryRemove(id, out _);
            _delegates.TryRemove(id, out _);
            _expressions.TryRemove(id, out _);
            _expressions_cache.TryRemove(id, out _);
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
        public bool TryGetVariable(int id, out double value) => _variables.TryGetValue(id, out value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetDelegate(int id, out DelegateFunction? func) => _delegates.TryGetValue(id, out func);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetExpression(int id, out CompiledExpression? expression) => _expressions.TryGetValue(id, out expression);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetCachedExpressionValue(int id, out double value)
        {
            if (_expressions_cache.TryGetValue(id, out var pair) && pair.version == Interlocked.Read(ref _writeVersion))
            {
                value = pair.value;
                return true;
            }
            value = 0;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void CacheExpressionValue(int id, double value)
        {
            _expressions_cache[id] = (value, Interlocked.Read(ref _writeVersion));
        }

        public IReadOnlyDictionary<int, double> GetVariablesSnapshot() => 
            new Dictionary<int, double>(_variables);

        public IReadOnlyDictionary<int, DelegateFunction> GetDelegatesSnapshot() => 
            new Dictionary<int, DelegateFunction>(_delegates);

        public IReadOnlyDictionary<int, CompiledExpression> GetExpressionsSnapshot() => 
            new Dictionary<int, CompiledExpression>(_expressions);
    }

}