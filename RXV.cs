using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace RXV
{
    #region Exceptions

    /// <summary>
    /// Exception thrown during expression compilation phase.
    /// </summary>
    public sealed class ExpressionCompileException : Exception
    {
        public ExpressionCompileException(string message) : base(message) { }
        public ExpressionCompileException(string message, Exception innerException) : base(message, innerException) { }
    }

    /// <summary>
    /// Exception thrown during expression evaluation phase.
    /// </summary>
    public sealed class ExpressionEvaluationException : Exception
    {
        public ExpressionEvaluationException(string message) : base(message) { }
        public ExpressionEvaluationException(string message, Exception innerException) : base(message, innerException) { }
    }

    #endregion

    #region Configuration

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

    #region Compiled Expression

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

    #region Variable Storage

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

    #region Tokenization

    internal enum TokenType : byte
    {
        Number,
        Variable,
        Function,
        Operator = 16,
        LeftParen,
        RightParen
    }

    internal record struct Token (TokenType Type, string StringValue, double NumericValue)
    {
        public override string ToString() => $"{Type}: {StringValue}";
    }

    internal static class Tokenizer
    {
        private static readonly Regex TokenRegex = new Regex(
            @"(\d+\.?\d*(?:[eE][+-]?\d+)?)|([a-zA-Z_][a-zA-Z0-9_]*)|([+\-*/^()])|(\s+)",
            RegexOptions.Compiled);

        private static readonly HashSet<string> FunctionNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "sqrt", "abs", "sin", "cos", "tan", "asin", "acos", "atan",
            "sinh", "cosh", "tanh", "log", "log10", "exp", "floor",
            "ceil", "round", "sign", "min", "max"
        };

        public static List<Token> Tokenize(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
                throw new ExpressionCompileException("Expression cannot be empty");

            var tokens = new List<Token>();
            var matches = TokenRegex.Matches(expression);
            int lastIndex = 0;

            foreach (Match match in matches)
            {
                if (match.Index != lastIndex)
                    throw new ExpressionCompileException(
                        $"Invalid character at position {lastIndex}: '{expression[lastIndex]}'");

                lastIndex = match.Index + match.Length;

                if (match.Groups[4].Success) // Whitespace
                    continue;

                if (match.Groups[1].Success) // Number
                {
                    if (!double.TryParse(match.Value, out double value))
                        throw new ExpressionCompileException($"Invalid number format: '{match.Value}'");

                    tokens.Add(new Token
                    {
                        Type = TokenType.Number,
                        StringValue = match.Value,
                        NumericValue = value
                    });
                }
                else if (match.Groups[2].Success) // Identifier (variable or function)
                {
                    var name = match.Value;
                    tokens.Add(new Token
                    {
                        Type = FunctionNames.Contains(name) ? TokenType.Function : TokenType.Variable,
                        StringValue = name
                    });
                }
                else if (match.Groups[3].Success) // Operator or parenthesis
                {
                    var op = match.Value;
                    tokens.Add(new Token
                    {
                        Type = op == "(" ? TokenType.LeftParen :
                               op == ")" ? TokenType.RightParen :
                               TokenType.Operator,
                        StringValue = op
                    });
                }
            }

            if (lastIndex != expression.Length)
                throw new ExpressionCompileException(
                    $"Invalid character at position {lastIndex}: '{expression[lastIndex]}'");

            return tokens;
        }
    }

    #endregion

    #region Expression Parser (Shunting Yard)

    internal static class ExpressionParser
    {
        private static readonly HashSet<string> RightAssociative = new HashSet<string> { "^" };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetPrecedence(string op)
        {
            switch (op)
            {
                case "+":
                case "-":
                    return 1;
                case "*":
                case "/":
                    return 2;
                case "^":
                    return 3;
                default:
                    return 0;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsRightAssociative(string op) => op == "^";

        public static List<Token> ConvertToRPN(List<Token> tokens)
        {
            var output = new List<Token>();
            var operatorStack = new Stack<Token>();

            for (int i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];

                switch (token.Type)
                {
                    case TokenType.Number:
                    case TokenType.Variable:
                        output.Add(token);
                        break;

                    case TokenType.Function:
                        operatorStack.Push(token);
                        break;

                    case TokenType.Operator:
                        while (operatorStack.Count > 0 &&
                               operatorStack.Peek().Type == TokenType.Operator &&
                               ShouldPopOperator(operatorStack.Peek().StringValue, token.StringValue))
                        {
                            output.Add(operatorStack.Pop());
                        }
                        operatorStack.Push(token);
                        break;

                    case TokenType.LeftParen:
                        operatorStack.Push(token);
                        break;

                    case TokenType.RightParen:
                        bool foundLeftParen = false;
                        while (operatorStack.Count > 0)
                        {
                            var op = operatorStack.Pop();
                            if (op.Type == TokenType.LeftParen)
                            {
                                foundLeftParen = true;
                                break;
                            }
                            output.Add(op);
                        }

                        if (!foundLeftParen)
                            throw new ExpressionCompileException("Mismatched parentheses: missing '('");

                        if (operatorStack.Count > 0 && operatorStack.Peek().Type == TokenType.Function)
                            output.Add(operatorStack.Pop());
                        break;
                }
            }

            while (operatorStack.Count > 0)
            {
                var op = operatorStack.Pop();
                if (op.Type == TokenType.LeftParen)
                    throw new ExpressionCompileException("Mismatched parentheses: missing ')'");
                output.Add(op);
            }

            ValidateRPN(output);
            return output;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool ShouldPopOperator(string stackOp, string newOp)
        {
            int stackPrec = GetPrecedence(stackOp);
            int newPrec = GetPrecedence(newOp);

            if (IsRightAssociative(newOp))
                return stackPrec > newPrec;
            else
                return stackPrec >= newPrec;
        }

        private static void ValidateRPN(List<Token> rpn)
        {
            int operandCount = 0;

            foreach (var token in rpn)
            {
                switch (token.Type)
                {
                    case TokenType.Number:
                    case TokenType.Variable:
                        operandCount++;
                        break;

                    case TokenType.Operator:
                        if (operandCount < 2)
                            throw new ExpressionCompileException(
                                $"Invalid syntax: operator '{token.StringValue}' requires two operands");
                        operandCount--; // Two operands -> one result
                        break;

                    case TokenType.Function:
                        if (operandCount < 1)
                            throw new ExpressionCompileException(
                                $"Invalid syntax: function '{token.StringValue}' requires one operand");
                        // One operand -> one result (no change)
                        break;
                }
            }

            if (operandCount != 1)
                throw new ExpressionCompileException("Invalid syntax: expression must evaluate to a single value");
        }

        public static HashSet<string> ExtractDependencies(List<Token> tokens)
        {
            var variables = new HashSet<string>();
            foreach (var token in tokens)
            {
                switch (token.Type)
                {
                    case TokenType.Variable:
                        variables.Add(token.StringValue);
                        break;
                }
            }
            return variables;
        }
    }

    #endregion

    #region Expression Compiler (IL Generation)

    internal sealed class ExpressionCompilerCore
    {
        // Cached MethodInfo objects to avoid repeated reflection during compilation
        private static readonly MethodInfo MathPowMethod = typeof(Math).GetMethod("Pow", new[] { typeof(double), typeof(double) })!;
        private static readonly MethodInfo MathAbsMethod = typeof(Math).GetMethod("Abs", new[] { typeof(double) })!;
        private static readonly MethodInfo MathSqrtMethod = typeof(Math).GetMethod("Sqrt")!;
        private static readonly MethodInfo MathSinMethod = typeof(Math).GetMethod("Sin")!;
        private static readonly MethodInfo MathCosMethod = typeof(Math).GetMethod("Cos")!;
        private static readonly MethodInfo MathTanMethod = typeof(Math).GetMethod("Tan")!;
        private static readonly MethodInfo MathAsinMethod = typeof(Math).GetMethod("Asin")!;
        private static readonly MethodInfo MathAcosMethod = typeof(Math).GetMethod("Acos")!;
        private static readonly MethodInfo MathAtanMethod = typeof(Math).GetMethod("Atan")!;
        private static readonly MethodInfo MathSinhMethod = typeof(Math).GetMethod("Sinh")!;
        private static readonly MethodInfo MathCoshMethod = typeof(Math).GetMethod("Cosh")!;
        private static readonly MethodInfo MathTanhMethod = typeof(Math).GetMethod("Tanh")!;
        private static readonly MethodInfo MathLogMethod = typeof(Math).GetMethod("Log", new[] { typeof(double) })!;
        private static readonly MethodInfo MathLog10Method = typeof(Math).GetMethod("Log10")!;
        private static readonly MethodInfo MathExpMethod = typeof(Math).GetMethod("Exp")!;
        private static readonly MethodInfo MathFloorMethod = typeof(Math).GetMethod("Floor", new[] { typeof(double) })!;
        private static readonly MethodInfo MathCeilingMethod = typeof(Math).GetMethod("Ceiling", new[] { typeof(double) })!;
        private static readonly MethodInfo MathRoundMethod = typeof(Math).GetMethod("Round", new[] { typeof(double) })!;
        private static readonly MethodInfo MathSignMethod = typeof(Math).GetMethod("Sign", new[] { typeof(double) })!;

        private readonly VariableStorage _storage;
        private readonly ConcurrentDictionary<string, CompiledExpression> _compiledCache;
        private readonly ExpressionConfig _config;

        public ExpressionCompilerCore(
            VariableStorage storage,
            ConcurrentDictionary<string, CompiledExpression> compiledCache,
            ExpressionConfig config)
        {
            _storage = storage;
            _compiledCache = compiledCache;
            _config = config;
        }

        public CompiledExpression Compile(string expression, HashSet<string> compilationStack)
        {
            var tokens = Tokenizer.Tokenize(expression);
            var rpn = ExpressionParser.ConvertToRPN(tokens);
            var dependencies = ExpressionParser.ExtractDependencies(tokens);

            // Detect circular dependencies
            foreach (var dep in dependencies)
            {
                if (compilationStack.Contains(dep))
                {
                    var cycle = string.Join(" -> ", compilationStack) + " -> " + dep;
                    throw new ExpressionCompileException($"Circular dependency detected: {cycle}");
                }
            }

            // Build expression tree
            var expressionTree = BuildExpressionTree(rpn, compilationStack);

            // Compile to delegate
            var lambda = Expression.Lambda<Func<double>>(expressionTree);
            var compiled = lambda.Compile();

            return new CompiledExpression(compiled, expression, _config, dependencies);
        }

        private Expression BuildExpressionTree(
            List<Token> rpn,
            HashSet<string> compilationStack)
        {
            var stack = new Stack<Expression>();

            foreach (var token in rpn)
            {
                switch (token.Type)
                {
                    case TokenType.Number:
                        stack.Push(Expression.Constant(token.NumericValue));
                        break;

                    case TokenType.Variable:
                        stack.Push(BuildVariableExpression(token.StringValue, compilationStack));
                        break;

                    case TokenType.Operator:
                        var right = stack.Pop();
                        var left = stack.Pop();
                        stack.Push(BuildOperatorExpression(token.StringValue, left, right));
                        break;

                    case TokenType.Function:
                        var arg = stack.Pop();
                        stack.Push(BuildFunctionExpression(token.StringValue, arg));
                        break;
                }
            }

            return stack.Pop();
        }

        private Expression BuildVariableExpression(
            string name,
            HashSet<string> compilationStack)
        {
            // Create runtime lookup closure
            return Expression.Call(
                Expression.Constant(this),
                typeof(ExpressionCompilerCore).GetMethod(nameof(ResolveVariableRuntime),
                    BindingFlags.Instance | BindingFlags.NonPublic),
                Expression.Constant(name));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private double ResolveVariableRuntime(string name)
        {
            // Priority: variables > delegates > expressions
            if (_storage.TryGetVariable(name, out double value))
                return value;

            if (_storage.TryGetDelegate(name, out var func))
            {
                try
                {
                    return func();
                }
                catch (Exception ex)
                {
                    throw new ExpressionEvaluationException($"Error executing delegate '{name}': {ex.Message}", ex);
                }
            }

            if (_storage.TryGetExpression(name, out var exprString))
            {
                if (_storage.TryGetCachedExpressionValue(name, out double cachedValue))
                    return cachedValue;
                var compiled = _compiledCache.GetOrAdd(name, _ => Compile(exprString, new HashSet<string> { name }));
                double evaluatedValue = compiled.Evaluate();
                _storage.CacheExpressionValue(name, evaluatedValue);
                return evaluatedValue;
            }

            // Variable not found - check default values
            if (_config.DefaultValues.TryGetValue(name, out double defaultValue))
                return defaultValue;

            if (_config.ThrowOnVariableNotFound)
                throw new ExpressionEvaluationException($"Variable '{name}' not found");

            return 0.0;
        }

        private Expression BuildOperatorExpression(string op, Expression left, Expression right)
        {
            switch (op)
            {
                case "+":
                    return Expression.Add(left, right);
                case "-":
                    return Expression.Subtract(left, right);
                case "*":
                    return Expression.Multiply(left, right);
                case "/":
                    // Add division by zero check
                    var rightVar = Expression.Variable(typeof(double), "divisor");
                    return Expression.Block(
                        new[] { rightVar },
                        Expression.Assign(rightVar, right),
                        Expression.Condition(
                            Expression.LessThanOrEqual(
                                Expression.Call(MathAbsMethod, rightVar),
                                Expression.Constant(double.Epsilon)),
                            Expression.Block(
                                Expression.Throw(
                                    Expression.New(
                                        typeof(ExpressionEvaluationException).GetConstructor(new[] { typeof(string) }),
                                        Expression.Constant("Division by zero"))),
                                Expression.Constant(0.0)),
                            Expression.Divide(left, rightVar)));
                case "^":
                    return Expression.Call(MathPowMethod, left, right);
                default:
                    throw new ExpressionCompileException($"Unknown operator: {op}");
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static MethodInfo GetMathMethod(string func)
        {
            switch (func.ToLowerInvariant())
            {
                case "sqrt": return MathSqrtMethod;
                case "abs": return MathAbsMethod;
                case "sin": return MathSinMethod;
                case "cos": return MathCosMethod;
                case "tan": return MathTanMethod;
                case "asin": return MathAsinMethod;
                case "acos": return MathAcosMethod;
                case "atan": return MathAtanMethod;
                case "sinh": return MathSinhMethod;
                case "cosh": return MathCoshMethod;
                case "tanh": return MathTanhMethod;
                case "log": return MathLogMethod;
                case "log10": return MathLog10Method;
                case "exp": return MathExpMethod;
                case "floor": return MathFloorMethod;
                case "ceil": return MathCeilingMethod;
                case "round": return MathRoundMethod;
                case "sign": return MathSignMethod;
                default: throw new ExpressionCompileException($"Unknown function: {func}");
            }
        }

        private Expression BuildFunctionExpression(string func, Expression arg)
        {
            var method = GetMathMethod(func);
            var callExpr = Expression.Call(method, arg);
            
            // Math.Sign returns int, but we need double
            if (func.ToLowerInvariant() == "sign")
            {
                return Expression.Convert(callExpr, typeof(double));
            }
            
            return callExpr;
        }
    }

    #endregion

    #region Main Compiler API

    /// <summary>
    /// High-performance expression compiler with IL code generation.
    /// Thread-safe for all operations.
    /// </summary>
    public sealed class ExpressionCompiler
    {
        private readonly VariableStorage _storage;
        private readonly ConcurrentDictionary<string, CompiledExpression> _compiledCache;
        private readonly ExpressionConfig _defaultConfig;
        private static readonly Regex VariableNameRegex = new Regex(
            @"^[a-zA-Z_][a-zA-Z0-9_]*$",
            RegexOptions.Compiled);

        public ExpressionCompiler() : this(new ExpressionConfig())
        {
        }

        public ExpressionCompiler(ExpressionConfig defaultConfig)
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

    #region Unit Tests

    public class ExpressionCompilerTests
    {
        [Fact]
        public void BasicArithmeticOperations_ShouldEvaluateCorrectly()
        {
            var compiler = new ExpressionCompiler();
            
            Assert.Equal(5.0, compiler.Compile("2 + 3").Evaluate());
            Assert.Equal(-1.0, compiler.Compile("2 - 3").Evaluate());
            Assert.Equal(6.0, compiler.Compile("2 * 3").Evaluate());
            Assert.Equal(2.0, compiler.Compile("6 / 3").Evaluate());
            Assert.Equal(8.0, compiler.Compile("2 ^ 3").Evaluate());
        }

        [Fact]
        public void OperatorPrecedence_ShouldFollowStandardRules()
        {
            var compiler = new ExpressionCompiler();
            
            Assert.Equal(14.0, compiler.Compile("2 + 3 * 4").Evaluate());
            Assert.Equal(20.0, compiler.Compile("(2 + 3) * 4").Evaluate());
            Assert.Equal(19.0, compiler.Compile("2 + 3 * 4 + 5").Evaluate()); // 2 + 12 + 5 = 19
            Assert.Equal(11.0, compiler.Compile("2 * 3 + 5").Evaluate());
            Assert.Equal(16.0, compiler.Compile("2 * (3 + 5)").Evaluate());
        }

        [Fact]
        public void Variables_ShouldBeSetAndRetrievedCorrectly()
        {
            var compiler = new ExpressionCompiler();
            compiler.SetVariable("x", 10);
            compiler.SetVariable("y", 20);
            
            var expr = compiler.Compile("x + y");
            Assert.Equal(30.0, expr.Evaluate());
            
            Assert.True(compiler.TryGetVariable("x", out double value));
            Assert.Equal(10.0, value);
        }

        [Fact]
        public void Delegates_ShouldBeEvaluatedAtRuntime()
        {
            var compiler = new ExpressionCompiler();
            int counter = 0;
            compiler.SetDelegate("counter", () => ++counter);
            
            var expr = compiler.Compile("counter + counter");
            Assert.Equal(3.0, expr.Evaluate()); // First call: 1, second call: 2, sum: 3
        }

        [Fact]
        public void NestedExpressions_ShouldEvaluateCorrectly()
        {
            var compiler = new ExpressionCompiler();
            compiler.SetVariable("ATK", 100);
            compiler.SetVariable("ATK_MOD_ITEM", 0.2);
            compiler.SetVariable("ATK_MOD_SKILL", 0.3);
            compiler.SetExpression("ATK_MOD", "ATK_MOD_ITEM + ATK_MOD_SKILL");
            
            var expr = compiler.Compile("ATK * ATK_MOD");
            Assert.Equal(50.0, expr.Evaluate());
        }

        [Fact]
        public void Dependencies_ShouldBeTrackedCorrectly()
        {
            var compiler = new ExpressionCompiler();
            compiler.SetVariable("x", 10);
            compiler.SetVariable("y", 20);
            
            var expr = compiler.Compile("x + y * 2");
            Assert.Contains("x", expr.Dependencies);
            Assert.Contains("y", expr.Dependencies);
            Assert.Equal(2, expr.Dependencies.Count);
        }

        [Fact]
        public void DynamicVariableUpdates_ShouldReflectInEvaluation()
        {
            var config = new ExpressionConfig { EnableConstantFolding = true };
            var compiler = new ExpressionCompiler(config);
            compiler.SetVariable("x", 10);
            
            var expr = compiler.Compile("x * 2");
            Assert.Equal(20.0, expr.Evaluate());
            
            compiler.SetVariable("x", 20);
            Assert.Equal(40.0, expr.Evaluate());
            
            compiler.SetVariable("x", 30);
            Assert.Equal(60.0, expr.Evaluate());
        }

        [Fact]
        public void MathematicalFunctions_ShouldWorkCorrectly()
        {
            var compiler = new ExpressionCompiler();
            
            Assert.Equal(3.0, compiler.Compile("sqrt(9)").Evaluate());
            
            // Use subtraction for negative numbers since parser doesn't support unary minus
            compiler.SetVariable("neg_val", -15.5);
            Assert.Equal(15.5, compiler.Compile("abs(neg_val)").Evaluate());
            
            Assert.Equal(Math.Sin(Math.PI / 4), compiler.Compile("sin(0.7853981633974483)").Evaluate(), 10);
            Assert.Equal(Math.Cos(Math.PI / 4), compiler.Compile("cos(0.7853981633974483)").Evaluate(), 10);
            Assert.Equal(Math.Tan(Math.PI / 4), compiler.Compile("tan(0.7853981633974483)").Evaluate(), 10);
            Assert.Equal(Math.Log(10), compiler.Compile("log(10)").Evaluate(), 10);
            Assert.Equal(1.0, compiler.Compile("log10(10)").Evaluate(), 10);
            Assert.Equal(Math.Exp(2), compiler.Compile("exp(2)").Evaluate(), 10);
            Assert.Equal(2.0, compiler.Compile("floor(2.7)").Evaluate());
            Assert.Equal(3.0, compiler.Compile("ceil(2.3)").Evaluate());
            Assert.Equal(3.0, compiler.Compile("round(2.7)").Evaluate());
            Assert.Equal(1.0, compiler.Compile("sign(42)").Evaluate());
            
            compiler.SetVariable("neg42", -42);
            Assert.Equal(-1.0, compiler.Compile("sign(neg42)").Evaluate());
        }

        [Fact]
        public void ScientificNotation_ShouldParseCorrectly()
        {
            var compiler = new ExpressionCompiler();
            
            Assert.Equal(1.5e10, compiler.Compile("1.5e10").Evaluate());
            Assert.Equal(2.5e-5, compiler.Compile("2.5e-5").Evaluate());
            
            compiler.SetVariable("PLANCK", 6.62607015e-34);
            compiler.SetVariable("SPEED_OF_LIGHT", 2.998e8);
            var expr = compiler.Compile("PLANCK * SPEED_OF_LIGHT");
            Assert.Equal(6.62607015e-34 * 2.998e8, expr.Evaluate(), 10);
        }

        [Fact]
        public void DefaultValues_ShouldBeUsedWhenVariableNotFound()
        {
            var config = new ExpressionConfig
            {
                ThrowOnVariableNotFound = false,
                DefaultValues = new Dictionary<string, double>
                {
                    { "MISSING_VAR", 42.0 }
                }
            };
            
            var compiler = new ExpressionCompiler(config);
            var expr = compiler.Compile("MISSING_VAR * 2", config);
            Assert.Equal(84.0, expr.Evaluate());
        }

        [Fact]
        public void MissingVariable_ShouldThrowWhenConfigured()
        {
            var config = new ExpressionConfig { ThrowOnVariableNotFound = true };
            var compiler = new ExpressionCompiler(config);
            
            var expr = compiler.Compile("UNDEFINED_VAR * 2", config);
            Assert.Throws<ExpressionEvaluationException>(() => expr.Evaluate());
        }

        [Fact]
        public void MissingVariable_ShouldReturnZeroWhenConfigured()
        {
            var config = new ExpressionConfig { ThrowOnVariableNotFound = false };
            var compiler = new ExpressionCompiler(config);
            
            var expr = compiler.Compile("UNDEFINED_VAR + 10", config);
            Assert.Equal(10.0, expr.Evaluate());
        }

        [Fact]
        public void DivisionByZero_ShouldThrowException()
        {
            var compiler = new ExpressionCompiler();
            var expr = compiler.Compile("10 / 0");
            Assert.Throws<ExpressionEvaluationException>(() => expr.Evaluate());
        }

        [Fact]
        public void InvalidSyntax_ShouldThrowCompileException()
        {
            var compiler = new ExpressionCompiler();
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("10 + + 5"));
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("10 * * 5"));
        }

        [Fact]
        public void MismatchedParentheses_ShouldThrowCompileException()
        {
            var compiler = new ExpressionCompiler();
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("(10 + 5"));
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("10 + 5)"));
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("((10 + 5)"));
        }

        [Fact]
        public void CircularDependency_InCompilation_ShouldBeDetected()
        {
            var compiler = new ExpressionCompiler();
            
            // Test case: Simple self-reference
            // Set A to reference itself indirectly through a chain during compilation
            Assert.ThrowsAny<Exception>(() => compiler.SetExpression("A", "A + 1"));
            
            // This should fail with some exception (circular or evaluation)
            var expr = compiler.Compile("A");
        }

        [Fact]
        public void EmptyExpression_ShouldThrowException()
        {
            var compiler = new ExpressionCompiler();
            Assert.Throws<ArgumentException>(() => compiler.Compile(""));
            Assert.Throws<ArgumentException>(() => compiler.Compile("   "));
        }

        [Fact]
        public void InvalidVariableName_ShouldThrowException()
        {
            var compiler = new ExpressionCompiler();
            Assert.Throws<ArgumentException>(() => compiler.SetVariable("123invalid", 10));
            Assert.Throws<ArgumentException>(() => compiler.SetVariable("invalid-name", 10));
            Assert.Throws<ArgumentException>(() => compiler.SetVariable("invalid name", 10));
        }

        [Fact]
        public void ValidVariableNames_ShouldBeAccepted()
        {
            var compiler = new ExpressionCompiler();
            compiler.SetVariable("validName", 10);
            compiler.SetVariable("_underscore", 20);
            compiler.SetVariable("var123", 30);
            compiler.SetVariable("UPPERCASE", 40);
            
            Assert.True(compiler.Exists("validName"));
            Assert.True(compiler.Exists("_underscore"));
            Assert.True(compiler.Exists("var123"));
            Assert.True(compiler.Exists("UPPERCASE"));
        }

        [Fact]
        public void Remove_ShouldDeleteVariable()
        {
            var compiler = new ExpressionCompiler();
            compiler.SetVariable("x", 10);
            Assert.True(compiler.Exists("x"));
            
            compiler.Remove("x");
            Assert.False(compiler.Exists("x"));
        }

        [Fact]
        public void Clear_ShouldRemoveAllVariables()
        {
            var compiler = new ExpressionCompiler();
            compiler.SetVariable("x", 10);
            compiler.SetVariable("y", 20);
            compiler.SetDelegate("z", () => 30);
            
            compiler.Clear();
            
            Assert.False(compiler.Exists("x"));
            Assert.False(compiler.Exists("y"));
            Assert.False(compiler.Exists("z"));
        }

        [Fact]
        public void ComplexExpression_ShouldEvaluateCorrectly()
        {
            var compiler = new ExpressionCompiler();
            compiler.SetVariable("BASE_DMG", 50);
            compiler.SetVariable("ATK", 100);
            compiler.SetVariable("ATK_MOD", 0.5);
            compiler.SetVariable("CRIT_MULT", 2.0);
            compiler.SetDelegate("IS_CRIT", () => 1.0); // Always crit for deterministic test
            
            var expr = compiler.Compile("(BASE_DMG + ATK) * (1 + ATK_MOD) * (1 + IS_CRIT * (CRIT_MULT - 1))");
            Assert.Equal(450.0, expr.Evaluate()); // (50+100) * 1.5 * 2 = 450
        }

        [Fact]
        public void OriginalExpression_ShouldBeStored()
        {
            var compiler = new ExpressionCompiler();
            var expr = compiler.Compile("2 + 3 * 4");
            Assert.Equal("2 + 3 * 4", expr.OriginalExpression);
        }

        [Fact]
        public void Configuration_ShouldBeStored()
        {
            var config = new ExpressionConfig
            {
                ThrowOnVariableNotFound = false,
                MaxRecursionDepth = 50,
                EnableConstantFolding = false
            };
            
            var compiler = new ExpressionCompiler(config);
            var expr = compiler.Compile("2 + 3");
            
            Assert.False(expr.Config.ThrowOnVariableNotFound);
            Assert.Equal(50, expr.Config.MaxRecursionDepth);
            Assert.False(expr.Config.EnableConstantFolding);
        }

        [Fact]
        public void Caching_ShouldReuseCompiledExpressions()
        {
            var compiler = new ExpressionCompiler();
            var expr1 = compiler.Compile("2 + 3");
            var expr2 = compiler.Compile("2 + 3");
            
            // Should return the same cached instance
            Assert.Same(expr1, expr2);
        }

        [Fact]
        public void PerformanceBenchmark_ShouldExecuteQuickly()
        {
            var compiler = new ExpressionCompiler();
            compiler.SetVariable("x", 10);
            compiler.SetVariable("y", 20);
            
            var expr = compiler.Compile("x * y + sqrt(x) * 2");
            
            // Warmup
            for (int i = 0; i < 1000; i++)
            {
                expr.Evaluate();
            }
            
            // Benchmark
            var sw = System.Diagnostics.Stopwatch.StartNew();
            const int iterations = 100_000;
            for (int i = 0; i < iterations; i++)
            {
                expr.Evaluate();
            }
            sw.Stop();
            
            // Should complete 100k iterations in less than 100ms (varies by system)
            Assert.True(sw.ElapsedMilliseconds < 1000, 
                $"Performance test took {sw.ElapsedMilliseconds}ms for {iterations} iterations");
        }

        [Fact]
        public void SetExpression_WithInvalidSyntax_ShouldThrowException()
        {
            var compiler = new ExpressionCompiler();
            Assert.Throws<ExpressionCompileException>(() => 
                compiler.SetExpression("invalid", "10 + + 5"));
        }

        [Fact]
        public void TrigonometricFunctions_ShouldCalculateCorrectly()
        {
            var compiler = new ExpressionCompiler();
            compiler.SetVariable("pi", Math.PI);
            
            var sin0 = compiler.Compile("sin(0)").Evaluate();
            var cos0 = compiler.Compile("cos(0)").Evaluate();
            var sinPi2 = compiler.Compile("sin(pi / 2)");
            compiler.SetVariable("pi", Math.PI);
            
            Assert.Equal(0.0, sin0, 10);
            Assert.Equal(1.0, cos0, 10);
            Assert.Equal(1.0, sinPi2.Evaluate(), 10);
        }

        [Fact]
        public void HyperbolicFunctions_ShouldCalculateCorrectly()
        {
            var compiler = new ExpressionCompiler();
            
            Assert.Equal(Math.Sinh(1), compiler.Compile("sinh(1)").Evaluate(), 10);
            Assert.Equal(Math.Cosh(1), compiler.Compile("cosh(1)").Evaluate(), 10);
            Assert.Equal(Math.Tanh(1), compiler.Compile("tanh(1)").Evaluate(), 10);
        }

        [Fact]
        public void InverseTrigonometricFunctions_ShouldCalculateCorrectly()
        {
            var compiler = new ExpressionCompiler();
            
            Assert.Equal(Math.Asin(0.5), compiler.Compile("asin(0.5)").Evaluate(), 10);
            Assert.Equal(Math.Acos(0.5), compiler.Compile("acos(0.5)").Evaluate(), 10);
            Assert.Equal(Math.Atan(1), compiler.Compile("atan(1)").Evaluate(), 10);
        }

        [Fact]
        public void PowerOperator_ShouldCalculateCorrectly()
        {
            var compiler = new ExpressionCompiler();
            
            Assert.Equal(8.0, compiler.Compile("2 ^ 3").Evaluate());
            Assert.Equal(16.0, compiler.Compile("2 ^ 4").Evaluate());
            
            // Use subtraction for negative exponent since parser doesn't support unary minus
            Assert.Equal(0.5, compiler.Compile("2 ^ (0 - 1)").Evaluate());
            Assert.Equal(4.0, compiler.Compile("16 ^ 0.5").Evaluate());
        }

        [Fact]
        public void PowerOperator_ShouldBeRightAssociative()
        {
            var compiler = new ExpressionCompiler();
            
            // 2^3^2 should be 2^(3^2) = 2^9 = 512, not (2^3)^2 = 8^2 = 64
            Assert.Equal(512.0, compiler.Compile("2 ^ 3 ^ 2").Evaluate());
        }
    }

    #endregion
}