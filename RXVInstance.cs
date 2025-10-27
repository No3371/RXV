using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace RXV
{
    /// <summary>
    /// High-performance expression compiler with IL code generation.
    /// Thread-safe for all operations.
    /// Uses NamedIdRegistry for string-to-int mapping of variable/function/expression names.
    /// </summary>
    public sealed class RXVInstance
    {
        private readonly VariableStorage _storage;
        private readonly ConcurrentDictionary<string, CompiledExpression> _compiledCache;
        private readonly ExpressionConfig _defaultConfig;
        private readonly NamedIdRegistry _registry;
        private static readonly Regex VariableNameRegex = new Regex(
            @"^[a-zA-Z_][a-zA-Z0-9_]*$",
            RegexOptions.Compiled);

        public RXVInstance(NamedIdRegistry registry) : this(registry, new ExpressionConfig())
        {
        }

        public RXVInstance(NamedIdRegistry registry, ExpressionConfig defaultConfig)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _defaultConfig = defaultConfig?.Clone() ?? new ExpressionConfig();
            _storage = new VariableStorage();
            _compiledCache = new ConcurrentDictionary<string, CompiledExpression>();
        }

        /// <summary>
        /// Gets the NamedIdRegistry used by this instance.
        /// </summary>
        public NamedIdRegistry Registry => _registry;

        /// <summary>
        /// Sets a numeric variable. Thread-safe.
        /// Invalidates cache for expressions depending on this variable.
        /// </summary>
        public void SetVariable(string name, double value)
        {
            ValidateVariableName(name);
            var id = _registry.GetOrRegister(name).Value;
            SetVariable(id, value);
        }

        /// <summary>
        /// Sets a numeric variable by RefId. Thread-safe.
        /// Invalidates cache for expressions depending on this variable.
        /// More efficient than string-based API as it avoids registry lookup.
        /// </summary>
        public void SetVariable(NamedIdRegistry.RefId id, double value)
        {
            SetVariable(id.Value, value);
        }

        /// <summary>
        /// Sets a numeric variable by int ID. Thread-safe.
        /// Invalidates cache for expressions depending on this variable.
        /// Most efficient API - direct storage access without registry lookup.
        /// </summary>
        public void SetVariable(int id, double value)
        {
            _storage.SetVariable(id, value);
            InvalidateDependentExpressions(id);
        }

        /// <summary>
        /// Sets a delegate function. Thread-safe.
        /// Invalidates cache for expressions depending on this delegate.
        /// </summary>
        public void SetDelegate(string name, Func<double> function)
        {
            ValidateVariableName(name);
            if (function == null)
                throw new ArgumentNullException(nameof(function));

            var id = _registry.GetOrRegister(name).Value;
            SetDelegate(id, function);
        }

        /// <summary>
        /// Sets a delegate function by RefId. Thread-safe.
        /// Invalidates cache for expressions depending on this delegate.
        /// More efficient than string-based API as it avoids registry lookup.
        /// </summary>
        public void SetDelegate(NamedIdRegistry.RefId id, Func<double> function)
        {
            if (function == null)
                throw new ArgumentNullException(nameof(function));
            SetDelegate(id.Value, function);
        }

        /// <summary>
        /// Sets a delegate function by int ID. Thread-safe.
        /// Invalidates cache for expressions depending on this delegate.
        /// Most efficient API - direct storage access without registry lookup.
        /// </summary>
        public void SetDelegate(int id, Func<double> function)
        {
            if (function == null)
                throw new ArgumentNullException(nameof(function));
            _storage.SetDelegate(id, function);
            InvalidateDependentExpressions(id);
        }

        /// <summary>
        /// Sets an expression string. Thread-safe.
        /// Invalidates cache for expressions depending on this expression.
        /// </summary>
        public void SetExpression(string name, string expression)
        {
            ValidateVariableName(name);
            if (string.IsNullOrWhiteSpace(expression))
                throw new ArgumentException("Expression cannot be null or empty", nameof(expression));

            // Validate syntax before setting
            try
            {
                var tokens = Tokenizer.Tokenize(expression);
                ExpressionParser.ConvertToRPN(tokens);
                if (tokens.Any(t => t.Type == TokenType.Variable && t.StringValue == name))
                {
                    throw new ExpressionCompileException($"Expression for '{name}' cannot reference itself");
                }
            }
            catch (Exception ex)
            {
                throw new ExpressionCompileException($"Invalid expression for '{name}': {ex.Message}", ex);
            }

            var id = _registry.GetOrRegister(name).Value;
            SetExpression(id, expression);
        }

        /// <summary>
        /// Sets an expression string by RefId. Thread-safe.
        /// Invalidates cache for expressions depending on this expression.
        /// More efficient than string-based API as it avoids registry lookup.
        /// </summary>
        public void SetExpression(NamedIdRegistry.RefId id, string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
                throw new ArgumentException("Expression cannot be null or empty", nameof(expression));

            // Validate syntax - check for self-reference using the RefId's key
            try
            {
                var tokens = Tokenizer.Tokenize(expression);
                ExpressionParser.ConvertToRPN(tokens);
                if (tokens.Any(t => t.Type == TokenType.Variable && t.StringValue == id.Key))
                {
                    throw new ExpressionCompileException($"Expression for '{id.Key}' cannot reference itself");
                }
            }
            catch (Exception ex)
            {
                throw new ExpressionCompileException($"Invalid expression for '{id.Key}': {ex.Message}", ex);
            }

            SetExpression(id.Value, expression);
        }

        /// <summary>
        /// Sets an expression string by int ID. Thread-safe.
        /// Invalidates cache for expressions depending on this expression.
        /// Most efficient API - direct storage access without registry lookup.
        /// Note: Self-reference validation is skipped in this overload for performance.
        /// </summary>
        public void SetExpression(int id, string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
                throw new ArgumentException("Expression cannot be null or empty", nameof(expression));

            _storage.SetExpression(id, expression);
            InvalidateDependentExpressions(id);
        }

        /// <summary>
        /// Removes a variable, delegate, or expression. Thread-safe.
        /// </summary>
        public void Remove(string name)
        {
            if (!_registry.TryGet(name, out int id))
                return; // Not registered, nothing to remove
            
            Remove(id);
        }

        /// <summary>
        /// Removes a variable, delegate, or expression by RefId. Thread-safe.
        /// More efficient than string-based API as it avoids registry lookup.
        /// </summary>
        public void Remove(NamedIdRegistry.RefId id)
        {
            Remove(id.Value);
        }

        /// <summary>
        /// Removes a variable, delegate, or expression by int ID. Thread-safe.
        /// Most efficient API - direct storage access without registry lookup.
        /// </summary>
        public void Remove(int id)
        {
            _storage.Remove(id);
            InvalidateDependentExpressions(id);
        }

        /// <summary>
        /// Clears all variables, delegates, and expressions. Thread-safe.
        /// </summary>
        public void Clear()
        {
            _storage.Clear();
            _compiledCache.Clear();
        }

        /// <summary>
        /// Compiles an expression to highly optimized IL code. Thread-safe.
        /// Uses caching for identical expressions.
        /// </summary>
        public CompiledExpression Compile(string expression, ExpressionConfig config = null)
        {
            if (string.IsNullOrWhiteSpace(expression))
                throw new ArgumentException("Expression cannot be null or empty", nameof(expression));

            config = config ?? _defaultConfig;

            // Check cache
            var cacheKey = $"{expression}|{GetConfigHash(config)}";
            if (_compiledCache.TryGetValue(cacheKey, out var cached))
                return cached;

            // Compile new
            var compiler = new ExpressionCompilerCore(_storage, _compiledCache, config, _registry);
            var compiled = compiler.Compile(expression, new HashSet<int>());

            _compiledCache.TryAdd(cacheKey, compiled);
            return compiled;
        }

        /// <summary>
        /// Gets the current value of a variable. Thread-safe.
        /// </summary>
        public bool TryGetVariable(string name, out double value)
        {
            if (!_registry.TryGet(name, out int id))
            {
                value = 0;
                return false;
            }
            return TryGetVariable(id, out value);
        }

        /// <summary>
        /// Gets the current value of a variable by RefId. Thread-safe.
        /// More efficient than string-based API as it avoids registry lookup.
        /// </summary>
        public bool TryGetVariable(NamedIdRegistry.RefId id, out double value)
        {
            return TryGetVariable(id.Value, out value);
        }

        /// <summary>
        /// Gets the current value of a variable by int ID. Thread-safe.
        /// Most efficient API - direct storage access without registry lookup.
        /// </summary>
        public bool TryGetVariable(int id, out double value)
        {
            return _storage.TryGetVariable(id, out value);
        }

        /// <summary>
        /// Checks if a variable, delegate, or expression exists. Thread-safe.
        /// </summary>
        public bool Exists(string name)
        {
            if (!_registry.TryGet(name, out int id))
                return false;
                
            return Exists(id);
        }

        /// <summary>
        /// Checks if a variable, delegate, or expression exists by RefId. Thread-safe.
        /// More efficient than string-based API as it avoids registry lookup.
        /// </summary>
        public bool Exists(NamedIdRegistry.RefId id)
        {
            return Exists(id.Value);
        }

        /// <summary>
        /// Checks if a variable, delegate, or expression exists by int ID. Thread-safe.
        /// Most efficient API - direct storage access without registry lookup.
        /// </summary>
        public bool Exists(int id)
        {
            return _storage.TryGetVariable(id, out _) ||
                   _storage.TryGetDelegate(id, out _) ||
                   _storage.TryGetExpression(id, out _);
        }

        private static void ValidateVariableName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Variable name cannot be null or empty");

            if (!VariableNameRegex.IsMatch(name))
                throw new ArgumentException(
                    $"Invalid variable name '{name}'. Must start with letter or underscore " +
                    "and contain only letters, numbers, and underscores.");
        }

        private void InvalidateDependentExpressions(int variableId)
        {
            // Clear all cached expressions that depend on this variable
            var toRemove = _compiledCache.Keys
                .Where(key => _compiledCache.TryGetValue(key, out var expr) &&
                              expr.Dependencies.Contains(variableId))
                .ToList();

            foreach (var key in toRemove)
                _compiledCache.TryRemove(key, out _);
        }

        private static string GetConfigHash(ExpressionConfig config)
        {
            return $"{config.ThrowOnVariableNotFound}|{config.MaxRecursionDepth}|{config.EnableConstantFolding}";
        }
    }
}