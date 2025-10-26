namespace RXV
{
    /// <summary>
    /// Exception thrown during expression evaluation phase.
    /// </summary>
    public sealed class ExpressionEvaluationException : Exception
    {
        public ExpressionEvaluationException(string message) : base(message) { }
        public ExpressionEvaluationException(string message, Exception innerException) : base(message, innerException) { }
    }

    #endregion
}