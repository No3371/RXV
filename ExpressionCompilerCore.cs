using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace RXV
{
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
        private static readonly MethodInfo MathRandomMethod = typeof(Random).GetMethod("NextDouble")!;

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

                    case TokenType.UnaryOperator:
                        var operand = stack.Pop();
                        stack.Push(BuildUnaryOperatorExpression(token.StringValue, operand));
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

        private Expression BuildUnaryOperatorExpression(string op, Expression operand)
        {
            switch (op)
            {
                case "-":
                    return Expression.Negate(operand);
                case "+":
                    return operand; // Unary + is identity
                default:
                    throw new ExpressionCompileException($"Unknown unary operator: {op}");
            }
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
                case "rand01": return MathRandomMethod;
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
}