namespace RXV
{
    /// <summary>
    /// Configuration options for expression compilation and evaluation.
    /// </summary>
    public sealed class ExpressionConfig
    {
        /// <summary>
        /// If true, throws exception when a variable is not found. If false, returns 0.0 or default value.
        /// </summary>
        public bool ThrowOnVariableNotFound { get; set; } = true;

        /// <summary>
        /// Default values for variables when not found and ThrowOnVariableNotFound is false.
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

        internal ExpressionConfig Clone()
        {
            return new ExpressionConfig
            {
                ThrowOnVariableNotFound = ThrowOnVariableNotFound,
                DefaultValues = DefaultValues,
                MaxRecursionDepth = MaxRecursionDepth,
                EnableConstantFolding = EnableConstantFolding
            };
        }
    }

    #endregion
}