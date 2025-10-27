namespace RXV
{
    /// <summary>
    /// Configuration options for expression compilation and evaluation.
    /// </summary>
    public sealed class ExpressionConfig
    {
        /// <summary>
        /// Default values for variables when not found. If a variable is not found and has no default value, an exception is thrown.
        /// </summary>
        public IReadOnlyDictionary<string, double> DefaultValues { get; set; } = new Dictionary<string, double>();

        /// <summary>
        /// Maximum recursion depth for nested expression evaluation (prevents stack overflow).
        /// </summary>
        public int MaxRecursionDepth { get; set; } = 100;

        /// <summary>
        /// Enable aggressive inline optimizations for variables known at compile time.
        /// </summary>
        public bool EnableConstantFolding { get; set; } = true;

        /// <summary>
        /// If true, skip reading and writing caches for this expression.
        /// Useful for expressions with side effects or random values.
        /// Noted that caching is an optimization at RXVInstance level, calling Evaluate() directly never uses the cache.
        /// </summary>
        public bool DoNotCache { get; set; } = false;

        internal ExpressionConfig Clone()
        {
            return new ExpressionConfig
            {
                DefaultValues = DefaultValues,
                MaxRecursionDepth = MaxRecursionDepth,
                EnableConstantFolding = EnableConstantFolding,
                DoNotCache = DoNotCache
            };
        }
    }
}