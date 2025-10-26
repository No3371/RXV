using System.Runtime.CompilerServices;

namespace RXV
{
    /// <summary>
    /// Represents a compiled expression optimized for high-performance evaluation.
    /// Thread-safe for evaluation after compilation.
    /// </summary>
    public sealed class CompiledExpression
    {
        private readonly Func<double> _compiledDelegate;
        private readonly string _originalExpression;
        private readonly ExpressionConfig _config;
        private readonly HashSet<string> _dependencies;

        internal CompiledExpression(
            Func<double> compiledDelegate,
            string originalExpression,
            ExpressionConfig config,
            HashSet<string> dependencies)
        {
            _compiledDelegate = compiledDelegate ?? throw new ArgumentNullException(nameof(compiledDelegate));
            _originalExpression = originalExpression ?? throw new ArgumentNullException(nameof(originalExpression));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _dependencies = dependencies ?? new HashSet<string>();
        }

        /// <summary>
        /// Evaluates the compiled expression. Thread-safe.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double Evaluate()
        {
            try
            {
                return _compiledDelegate();
            }
            catch (Exception ex) when (!(ex is ExpressionEvaluationException))
            {
                throw new ExpressionEvaluationException(
                    $"Error evaluating expression '{_originalExpression}': {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Gets the original expression string.
        /// </summary>
        public string OriginalExpression => _originalExpression;

        /// <summary>
        /// Gets the set of variable names this expression depends on.
        /// </summary>
        public IReadOnlySet<string> Dependencies => _dependencies;

        /// <summary>
        /// Gets the configuration used for this expression.
        /// </summary>
        public ExpressionConfig Config => _config;
    }

    #endregion
}