using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace RXV
{
    /// <summary>
    /// High-performance expression compiler with IL code generation.
    /// Thread-safe for all operations.
    /// </summary>
    public sealed class RXVInstance
    {
        private readonly VariableStorage _storage;
        private readonly ConcurrentDictionary<string, CompiledExpression> _compiledCache;
        private readonly ExpressionConfig _defaultConfig;
        private static readonly Regex VariableNameRegex = new Regex(
            @"^[a-zA-Z_][a-zA-Z0-9_]*$",
            RegexOptions.Compiled);

        public RXVInstance() : this(new ExpressionConfig())
        {
        }

        public RXVInstance(ExpressionConfig defaultConfig)
        {
            _defaultConfig = defaultConfig?.Clone() ?? new ExpressionConfig();
            _storage = new VariableStorage();
            _compiledCache = new ConcurrentDictionary<string, CompiledExpression>();
        }

        /// <summary>
        /// Sets a numeric variable. Thread-safe.
        /// Invalidates cache for expressions depending on this variable.
        /// </summary>
        public void SetVariable(string name, double value)
        {
            ValidateVariableName(name);
            _storage.SetVariable(name, value);
            InvalidateDependentExpressions(name);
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

            _storage.SetDelegate(name, function);
            InvalidateDependentExpressions(name);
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


            _storage.SetExpression(name, expression);
            InvalidateDependentExpressions(name);
        }

        /// <summary>
        /// Removes a variable, delegate, or expression. Thread-safe.
        /// </summary>
        public void Remove(string name)
        {
            _storage.Remove(name);
            InvalidateDependentExpressions(name);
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
            var compiler = new ExpressionCompilerCore(_storage, _compiledCache, config);
            var compiled = compiler.Compile(expression, new HashSet<string>());

            _compiledCache.TryAdd(cacheKey, compiled);
            return compiled;
        }

        /// <summary>
        /// Gets the current value of a variable. Thread-safe.
        /// </summary>
        public bool TryGetVariable(string name, out double value)
        {
            return _storage.TryGetVariable(name, out value);
        }

        /// <summary>
        /// Checks if a variable, delegate, or expression exists. Thread-safe.
        /// </summary>
        public bool Exists(string name)
        {
            return _storage.TryGetVariable(name, out _) ||
                   _storage.TryGetDelegate(name, out _) ||
                   _storage.TryGetExpression(name, out _);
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

        private void InvalidateDependentExpressions(string variableName)
        {
            // Clear all cached expressions that depend on this variable
            var toRemove = _compiledCache.Keys
                .Where(key => _compiledCache.TryGetValue(key, out var expr) &&
                              expr.Dependencies.Contains(variableName))
                .ToList();

            foreach (var key in toRemove)
                _compiledCache.TryRemove(key, out _);
        }

        private static string GetConfigHash(ExpressionConfig config)
        {
            return $"{config.ThrowOnVariableNotFound}|{config.MaxRecursionDepth}|{config.EnableConstantFolding}";
        }
    }

    #endregion
}