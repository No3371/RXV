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
        private static readonly MethodInfo MathRandomMethod = typeof(Util).GetMethod("Rand01")!;
        private static readonly MethodInfo MathStepMethod = typeof(Util).GetMethod("Step", new[] { typeof(double), typeof(double) })!;
        private static readonly MethodInfo MathMinMethod = typeof(Math).GetMethod("Min", new[] { typeof(double), typeof(double) })!;
        private static readonly MethodInfo MathMaxMethod = typeof(Math).GetMethod("Max", new[] { typeof(double), typeof(double) })!;
        private static readonly MethodInfo MathAtan2Method = typeof(Math).GetMethod("Atan2", new[] { typeof(double), typeof(double) })!;
        private static readonly MethodInfo MathClampMethod = typeof(Util).GetMethod("Clamp", new[] { typeof(double), typeof(double), typeof(double) })!;

        private readonly Storage _storage;
        private readonly ConcurrentDictionary<string, CompiledExpression> _compiledCache;
        private readonly NamedIdRegistry _registry;

        public ExpressionCompilerCore(
            Storage storage,
            ConcurrentDictionary<string, CompiledExpression> compiledCache,
            NamedIdRegistry registry)
        {
            _storage = storage;
            _compiledCache = compiledCache;
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        public CompiledExpression Compile(string expression, ExpressionConfig config, HashSet<int> compilationStack)
        {
            var tokens = Tokenizer.Tokenize(expression);
            var rpn = ExpressionParser.ConvertToRPN(tokens);
            
            // Extract string dependencies and convert to int IDs
            var stringDependencies = ExpressionParser.ExtractDependencies(tokens);
            var dependencies = new HashSet<int>();
            
            foreach (var depName in stringDependencies)
            {
                var depId = _registry.GetOrRegister(depName).Value;
                dependencies.Add(depId);
                
                // Detect circular dependencies
                if (compilationStack.Contains(depId))
                {
                    var cycleNames = compilationStack.Select(id => 
                        _registry.TryGetName(id, out var name) ? name : $"ID:{id}");
                    var cycle = string.Join(" -> ", cycleNames) + " -> " + depName;
                    throw new ExpressionCompileException($"Circular dependency detected: {cycle}");
                }
            }

            // Build expression tree
            var expressionTree = BuildExpressionTree(rpn, config, compilationStack);

            // Compile to delegate
            var lambda = Expression.Lambda<Func<double>>(expressionTree);
            var compiled = lambda.Compile();

            return new CompiledExpression(compiled, expression, config, dependencies);
        }

        private Expression BuildExpressionTree(
            List<Token> rpn,
            ExpressionConfig config,
            HashSet<int> compilationStack)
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
                        stack.Push(BuildVariableExpression(token.StringValue, config, compilationStack));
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
                        // Pop arguments based on arity
                        var args = new Expression[token.Arity];
                        for (int j = token.Arity - 1; j >= 0; j--)
                        {
                            args[j] = stack.Pop();
                        }
                        stack.Push(BuildFunctionExpression(token.StringValue, args));
                        break;
                }
            }

            return stack.Pop();
        }

        private Expression BuildVariableExpression(
            string name,
            ExpressionConfig config,
            HashSet<int> compilationStack)
        {
            // Map string name to int ID
            var id = _registry.GetOrRegister(name).Value;
            
            // Create runtime lookup closure using int ID
            return Expression.Call(
                Expression.Constant(this),
                typeof(ExpressionCompilerCore).GetMethod(nameof(ResolveVariableRuntime),
                    BindingFlags.Instance | BindingFlags.NonPublic)!,
                Expression.Constant(id),
                Expression.Constant(config));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private double ResolveVariableRuntime(int id, ExpressionConfig config)
        {
            // Priority: variables > delegates > expressions
            if (_storage.TryGetVariable(id, out double value))
                return value;

            if (_storage.TryGetDelegate(id, out var func))
            {
                try
                {
                    return func!();
                }
                catch (Exception ex)
                {
                    throw new ExpressionEvaluationException($"Error executing delegate with ID '{id}': {ex.Message}", ex);
                }
            }

            if (_storage.TryGetExpression(id, out var compiledExpr))
            {
                // Check cache only if DoNotCache is false
                if (!compiledExpr!.Config.DoNotCache && _storage.TryGetCachedExpressionValue(id, out double cachedValue))
                    return cachedValue;
                
                double evaluatedValue = compiledExpr.Evaluate();
                
                // Cache the result only if DoNotCache is false
                if (!compiledExpr.Config.DoNotCache)
                    _storage.CacheExpressionValue(id, evaluatedValue);
                    
                return evaluatedValue;
            }

            // Variable not found - check default values by getting the name back from registry
            if (_registry.TryGetName(id, out string name) && 
                config.DefaultValues != null && config.DefaultValues.TryGetValue(name, out double defaultValue))
            {
                return defaultValue;
            }

            // Always throw when variable not found and no default value
            var varName = _registry.TryGetName(id, out var n) ? $"'{n}' (ID: {id})" : $"with ID '{id}'";
            throw new ExpressionEvaluationException($"Variable {varName} not found");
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
                                        typeof(ExpressionEvaluationException).GetConstructor(new[] { typeof(string) })!,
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
        private static MethodInfo GetMathMethod(string func, int arity)
        {
            switch (func.ToLowerInvariant())
            {
                case "rand01": return MathRandomMethod;

                // Single-argument functions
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
                
                // Two-argument functions
                case "pow": return MathPowMethod;
                case "step": return MathStepMethod;
                case "min": return MathMinMethod;
                case "max": return MathMaxMethod;
                case "atan2": return MathAtan2Method;
                
                // Three-argument functions
                case "clamp": return MathClampMethod;
                
                default: throw new ExpressionCompileException($"Unknown function: {func}");
            }
        }

        private Expression BuildFunctionExpression(string func, Expression[] args)
        {
            // Validate argument count for each function
            var expectedArity = func.ToLowerInvariant() switch
            {
                "rand01" => 0,
                "sqrt" or "abs" or "sin" or "cos" or "tan" or "asin" or "acos" or "atan" 
                    or "sinh" or "cosh" or "tanh" or "log" or "log10" or "exp" 
                    or "floor" or "ceil" or "round" or "sign" => 1,
                "pow" or "step" or "min" or "max" or "atan2" => 2,
                "clamp" => 3,
                _ => -1
            };
            
            if (expectedArity == -1)
                throw new ExpressionCompileException($"Unknown function: {func}");
                
            if (args.Length != expectedArity)
                throw new ExpressionCompileException(
                    $"Function '{func}' expects {expectedArity} argument(s), but {args.Length} provided");
            
            var method = GetMathMethod(func, args.Length);
            
            var callExpr = Expression.Call(method, args);
            
            // Math.Sign returns int, but we need double
            if (func.ToLowerInvariant() == "sign")
            {
                return Expression.Convert(callExpr, typeof(double));
            }
            
            return callExpr;
        }
    }
}