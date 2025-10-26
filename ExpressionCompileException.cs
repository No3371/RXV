namespace RXV
{
    /// <summary>
    /// Exception thrown during expression compilation phase.
    /// </summary>
    public sealed class ExpressionCompileException : Exception
    {
        public ExpressionCompileException(string message) : base(message) { }
        public ExpressionCompileException(string message, Exception innerException) : base(message, innerException) { }
    }

    #endregion
}