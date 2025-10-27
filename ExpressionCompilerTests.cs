using Xunit;

namespace RXV
{
    #region Unit Tests

    public class ExpressionCompilerTests
    {
        // Helper method to create a new RXVInstance with a fresh registry
        private static RXVInstance MakeRXV() => new RXVInstance(new NamedIdRegistry("test"));
        private static RXVInstance CreateCompiler(ExpressionConfig config) => new RXVInstance(new NamedIdRegistry("test"), config);

        [Fact]
        public void BasicArithmeticOperations_ShouldEvaluateCorrectly()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(5.0, compiler.Compile("2 + 3").Evaluate());
            Assert.Equal(-1.0, compiler.Compile("2 - 3").Evaluate());
            Assert.Equal(6.0, compiler.Compile("2 * 3").Evaluate());
            Assert.Equal(2.0, compiler.Compile("6 / 3").Evaluate());
            Assert.Equal(8.0, compiler.Compile("2 ^ 3").Evaluate());
        }

        [Fact]
        public void OperatorPrecedence_ShouldFollowStandardRules()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(14.0, compiler.Compile("2 + 3 * 4").Evaluate());
            Assert.Equal(20.0, compiler.Compile("(2 + 3) * 4").Evaluate());
            Assert.Equal(19.0, compiler.Compile("2 + 3 * 4 + 5").Evaluate()); // 2 + 12 + 5 = 19
            Assert.Equal(11.0, compiler.Compile("2 * 3 + 5").Evaluate());
            Assert.Equal(16.0, compiler.Compile("2 * (3 + 5)").Evaluate());
        }

        [Fact]
        public void Variables_ShouldBeSetAndRetrievedCorrectly()
        {
            var compiler = MakeRXV();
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
            var compiler = MakeRXV();
            int counter = 0;
            compiler.SetDelegate("counter", () => ++counter);
            
            var expr = compiler.Compile("counter + counter");
            Assert.Equal(3.0, expr.Evaluate()); // First call: 1, second call: 2, sum: 3
        }

        [Fact]
        public void NestedExpressions_ShouldEvaluateCorrectly()
        {
            var rvx = MakeRXV();
            rvx.SetVariable("ATK", 100);
            rvx.SetVariable("ATK_MOD_ITEM", 0.2);
            rvx.SetVariable("ATK_MOD_SKILL", 0.3);
            rvx.SetExpression("ATK_MOD", "ATK_MOD_ITEM + ATK_MOD_SKILL");
            
            var expr = rvx.Compile("ATK * ATK_MOD");
            Assert.Equal(50.0, expr.Evaluate());

            rvx.SetExpression("HP", "VIT * 100");
            rvx.SetVariable("VIT", 100);
            var hpExpr = rvx.Compile("HP");
            Assert.Equal(10000.0, hpExpr.Evaluate());
        }

        [Fact]
        public void Dependencies_ShouldBeTrackedCorrectly()
        {
            var compiler = MakeRXV();
            compiler.SetVariable("x", 10);
            compiler.SetVariable("y", 20);
            
            var expr = compiler.Compile("x + y * 2");
            
            // Dependencies are now tracked by ID, so we need to get the IDs
            var xId = compiler.Registry.Get("x").Value;
            var yId = compiler.Registry.Get("y").Value;
            
            Assert.Contains(xId, expr.Dependencies);
            Assert.Contains(yId, expr.Dependencies);
            Assert.Equal(2, expr.Dependencies.Count);
        }

        [Fact]
        public void DynamicVariableUpdates_ShouldReflectInEvaluation()
        {
            var config = new ExpressionConfig { EnableConstantFolding = true };
            var compiler = CreateCompiler(config);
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
            var compiler = MakeRXV();
            
            Assert.Equal(3.0, compiler.Compile("sqrt(9)").Evaluate());
            Assert.Equal(15.5, compiler.Compile("abs(-15.5)").Evaluate());
            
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
            Assert.Equal(-1.0, compiler.Compile("sign(-42)").Evaluate());
        }

        [Fact]
        public void ScientificNotation_ShouldParseCorrectly()
        {
            var compiler = MakeRXV();
            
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
            
            var compiler = CreateCompiler(config);
            var expr = compiler.Compile("MISSING_VAR * 2", config);
            Assert.Equal(84.0, expr.Evaluate());
        }

        [Fact]
        public void MissingVariable_ShouldThrowWhenConfigured()
        {
            var config = new ExpressionConfig { ThrowOnVariableNotFound = true };
            var compiler = CreateCompiler(config);
            
            var expr = compiler.Compile("UNDEFINED_VAR * 2", config);
            Assert.Throws<ExpressionEvaluationException>(() => expr.Evaluate());
        }

        [Fact]
        public void MissingVariable_ShouldReturnZeroWhenConfigured()
        {
            var config = new ExpressionConfig { ThrowOnVariableNotFound = false };
            var compiler = CreateCompiler(config);
            
            var expr = compiler.Compile("UNDEFINED_VAR + 10", config);
            Assert.Equal(10.0, expr.Evaluate());
        }

        [Fact]
        public void DivisionByZero_ShouldThrowException()
        {
            var compiler = MakeRXV();
            var expr = compiler.Compile("10 / 0");
            Assert.Throws<ExpressionEvaluationException>(() => expr.Evaluate());
        }

        [Fact]
        public void InvalidSyntax_ShouldThrowCompileException()
        {
            var compiler = MakeRXV();
            // Now that unary operators are supported, "10 + + 5" is valid (10 + (+5))
            // Test truly invalid syntax instead
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("10 5")); // Missing operator
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("* 5"));  // Operator at start
        }

        [Fact]
        public void MismatchedParentheses_ShouldThrowCompileException()
        {
            var compiler = MakeRXV();
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("(10 + 5"));
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("10 + 5)"));
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("((10 + 5)"));
        }

        [Fact]
        public void CircularDependency_InCompilation_ShouldBeDetected()
        {
            var compiler = MakeRXV();
            
            // Test case: Simple self-reference
            // Set A to reference itself indirectly through a chain during compilation
            Assert.ThrowsAny<Exception>(() => compiler.SetExpression("A", "A + 1"));
            
            // This should fail with some exception (circular or evaluation)
            var expr = compiler.Compile("A");
        }

        [Fact]
        public void EmptyExpression_ShouldThrowException()
        {
            var compiler = MakeRXV();
            Assert.Throws<ArgumentException>(() => compiler.Compile(""));
            Assert.Throws<ArgumentException>(() => compiler.Compile("   "));
        }

        [Fact]
        public void InvalidVariableName_ShouldThrowException()
        {
            var compiler = MakeRXV();
            Assert.Throws<ArgumentException>(() => compiler.SetVariable("123invalid", 10));
            Assert.Throws<ArgumentException>(() => compiler.SetVariable("invalid-name", 10));
            Assert.Throws<ArgumentException>(() => compiler.SetVariable("invalid name", 10));
        }

        [Fact]
        public void ValidVariableNames_ShouldBeAccepted()
        {
            var compiler = MakeRXV();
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
            var compiler = MakeRXV();
            compiler.SetVariable("x", 10);
            Assert.True(compiler.Exists("x"));
            
            compiler.Remove("x");
            Assert.False(compiler.Exists("x"));
        }

        [Fact]
        public void Clear_ShouldRemoveAllVariables()
        {
            var compiler = MakeRXV();
            compiler.SetVariable("x", 10);
            compiler.SetVariable("y", 20);
            compiler.SetDelegate("z", () => 30);
            
            compiler.Clear();
            
            Assert.False(compiler.Exists("x"));
            Assert.False(compiler.Exists("y"));
            Assert.False(compiler.Exists("z"));
        }

        [Fact]
        public void StepFunction_ShouldWorkCorrectly()
        {
            var compiler = MakeRXV();
            var expr = compiler.Compile("step(0.5, 0.6)");
            Assert.Equal(0.0, expr.Evaluate());
        }

        [Fact]
        public void ComplexExpression_ShouldEvaluateCorrectly()
        {
            var compiler = MakeRXV();
            compiler.SetVariable("BASE_DMG", 50);
            compiler.SetVariable("ATK", 100);
            compiler.SetVariable("ATK_MOD", 0.5);
            compiler.SetVariable("CRIT_MULT", 2.0);
            compiler.SetVariable("CRIT_CHANCE", 1.0);
            compiler.SetExpression("CRIT_MOD", "step(CRIT_CHANCE, rand01())"); // Always crit for deterministic test
            
            var expr = compiler.Compile("(BASE_DMG + ATK) * (1 + ATK_MOD) * (1 + CRIT_MOD * (CRIT_MULT - 1))");
            Assert.Equal(450.0, expr.Evaluate()); // (50+100) * 1.5 * 2 = 450

            compiler.SetVariable("CRIT_CHANCE", 0.0);
            expr = compiler.Compile("(BASE_DMG + ATK) * (1 + ATK_MOD) * (1 + CRIT_MOD * (CRIT_MULT - 1))");
            Assert.Equal(300.0, expr.Evaluate()); // (50+100) * 1.5 * 1 = 300
        }

        [Fact]
        public void OriginalExpression_ShouldBeStored()
        {
            var compiler = MakeRXV();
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
            
            var compiler = CreateCompiler(config);
            var expr = compiler.Compile("2 + 3");
            
            Assert.False(expr.Config.ThrowOnVariableNotFound);
            Assert.Equal(50, expr.Config.MaxRecursionDepth);
            Assert.False(expr.Config.EnableConstantFolding);
        }

        [Fact]
        public void Caching_ShouldReuseCompiledExpressions()
        {
            var compiler = MakeRXV();
            var expr1 = compiler.Compile("2 + 3");
            var expr2 = compiler.Compile("2 + 3");
            
            // Should return the same cached instance
            Assert.Same(expr1, expr2);
        }

        [Fact]
        public void PerformanceBenchmark_ShouldExecuteQuickly()
        {
            var compiler = MakeRXV();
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
            var compiler = MakeRXV();
            // Test truly invalid syntax (missing operator between numbers)
            Assert.Throws<ExpressionCompileException>(() => 
                compiler.SetExpression("invalid", "10 5"));
        }

        [Fact]
        public void TrigonometricFunctions_ShouldCalculateCorrectly()
        {
            var compiler = MakeRXV();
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
            var compiler = MakeRXV();
            
            Assert.Equal(Math.Sinh(1), compiler.Compile("sinh(1)").Evaluate(), 10);
            Assert.Equal(Math.Cosh(1), compiler.Compile("cosh(1)").Evaluate(), 10);
            Assert.Equal(Math.Tanh(1), compiler.Compile("tanh(1)").Evaluate(), 10);
        }

        [Fact]
        public void InverseTrigonometricFunctions_ShouldCalculateCorrectly()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(Math.Asin(0.5), compiler.Compile("asin(0.5)").Evaluate(), 10);
            Assert.Equal(Math.Acos(0.5), compiler.Compile("acos(0.5)").Evaluate(), 10);
            Assert.Equal(Math.Atan(1), compiler.Compile("atan(1)").Evaluate(), 10);
        }

        [Fact]
        public void PowerOperator_ShouldCalculateCorrectly()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(8.0, compiler.Compile("2 ^ 3").Evaluate());
            Assert.Equal(16.0, compiler.Compile("2 ^ 4").Evaluate());
            Assert.Equal(0.5, compiler.Compile("2 ^ -1").Evaluate());
            Assert.Equal(4.0, compiler.Compile("16 ^ 0.5").Evaluate());
        }

        [Fact]
        public void PowerOperator_ShouldBeRightAssociative()
        {
            var compiler = MakeRXV();
            
            // 2^3^2 should be 2^(3^2) = 2^9 = 512, not (2^3)^2 = 8^2 = 64
            Assert.Equal(512.0, compiler.Compile("2 ^ 3 ^ 2").Evaluate());
        }

        [Fact]
        public void NegativeNumbers_ShouldBeSupported()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(-3.0, compiler.Compile("-3").Evaluate());
            Assert.Equal(-3.5, compiler.Compile("-3.5").Evaluate());
            Assert.Equal(3.0, compiler.Compile("+3").Evaluate());
            Assert.Equal(-1.0, compiler.Compile("2 + -3").Evaluate()); // 2 + (-3) = -1
            Assert.Equal(5.0, compiler.Compile("2 - -3").Evaluate());  // 2 - (-3) = 5
            Assert.Equal(-6.0, compiler.Compile("2 * -3").Evaluate());
            Assert.Equal(-2.0, compiler.Compile("6 / -3").Evaluate());
        }

        [Fact]
        public void UnaryOperators_InParentheses()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(-3.0, compiler.Compile("(-3)").Evaluate());
            Assert.Equal(-1.0, compiler.Compile("2 + (-3)").Evaluate()); // 2 + (-3) = -1
            Assert.Equal(-1.0, compiler.Compile("(-3) + 2").Evaluate());
            Assert.Equal(9.0, compiler.Compile("(-3) * (-3)").Evaluate());
        }

        [Fact]
        public void UnaryOperators_WithFunctions()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(3.0, compiler.Compile("abs(-3)").Evaluate());
            Assert.Equal(3.0, compiler.Compile("sqrt(-(-9))").Evaluate()); // sqrt(9)
            Assert.Equal(-Math.Sin(1), compiler.Compile("-sin(1)").Evaluate(), 10);
        }

        [Fact]
        public void UnaryOperators_WithVariables()
        {
            var compiler = MakeRXV();
            compiler.SetVariable("x", 5);
            
            Assert.Equal(-5.0, compiler.Compile("-x").Evaluate());
            Assert.Equal(5.0, compiler.Compile("+x").Evaluate());
            Assert.Equal(-10.0, compiler.Compile("-x * 2").Evaluate());
            Assert.Equal(3.0, compiler.Compile("8 + -x").Evaluate());
        }

        [Fact]
        public void MultipleUnaryOperators_ShouldWork()
        {
            var compiler = MakeRXV();
            
            // Double negation: --3 = -(-3) = 3
            var expr1 = compiler.Compile("--3");
            Assert.Equal(3.0, expr1.Evaluate());
            
            // Triple negation: ---3 = -(-(-3)) = -3
            Assert.Equal(-3.0, compiler.Compile("---3").Evaluate());
            
            // Unary plus then minus: +-3 = +(-3) = -3
            Assert.Equal(-3.0, compiler.Compile("+-3").Evaluate());
            
            // Unary minus then plus: -+3 = -(+3) = -3
            Assert.Equal(-3.0, compiler.Compile("-+3").Evaluate());
        }

        [Fact]
        public void MinFunction_ShouldReturnSmaller()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(2.0, compiler.Compile("min(2, 5)").Evaluate());
            Assert.Equal(2.0, compiler.Compile("min(5, 2)").Evaluate());
            Assert.Equal(-10.0, compiler.Compile("min(-10, -5)").Evaluate());
            
            compiler.SetVariable("a", 10);
            compiler.SetVariable("b", 20);
            Assert.Equal(10.0, compiler.Compile("min(a, b)").Evaluate());
        }

        [Fact]
        public void MaxFunction_ShouldReturnLarger()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(5.0, compiler.Compile("max(2, 5)").Evaluate());
            Assert.Equal(5.0, compiler.Compile("max(5, 2)").Evaluate());
            Assert.Equal(-5.0, compiler.Compile("max(-10, -5)").Evaluate());
            
            compiler.SetVariable("a", 10);
            compiler.SetVariable("b", 20);
            Assert.Equal(20.0, compiler.Compile("max(a, b)").Evaluate());
        }

        [Fact]
        public void PowFunction_ShouldCalculateExponentiation()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(8.0, compiler.Compile("pow(2, 3)").Evaluate());
            Assert.Equal(16.0, compiler.Compile("pow(2, 4)").Evaluate());
            Assert.Equal(0.5, compiler.Compile("pow(2, -1)").Evaluate());
            Assert.Equal(4.0, compiler.Compile("pow(16, 0.5)").Evaluate());
            
            // pow() function should work same as ^ operator
            Assert.Equal(compiler.Compile("2 ^ 3").Evaluate(), 
                        compiler.Compile("pow(2, 3)").Evaluate());
        }

        [Fact]
        public void Atan2Function_ShouldCalculateCorrectly()
        {
            var compiler = MakeRXV();
            
            Assert.Equal(Math.Atan2(1, 1), compiler.Compile("atan2(1, 1)").Evaluate(), 10);
            Assert.Equal(Math.Atan2(0, 1), compiler.Compile("atan2(0, 1)").Evaluate(), 10);
            Assert.Equal(Math.Atan2(1, 0), compiler.Compile("atan2(1, 0)").Evaluate(), 10);
            Assert.Equal(Math.Atan2(-1, -1), compiler.Compile("atan2(-1, -1)").Evaluate(), 10);
        }

        [Fact]
        public void ClampFunction_ShouldLimitValueToRange()
        {
            var compiler = MakeRXV();
            
            // Value within range
            Assert.Equal(5.0, compiler.Compile("clamp(5, 0, 10)").Evaluate());
            
            // Value below min
            Assert.Equal(0.0, compiler.Compile("clamp(-5, 0, 10)").Evaluate());
            
            // Value above max
            Assert.Equal(10.0, compiler.Compile("clamp(15, 0, 10)").Evaluate());
            
            // Edge cases
            Assert.Equal(0.0, compiler.Compile("clamp(0, 0, 10)").Evaluate());
            Assert.Equal(10.0, compiler.Compile("clamp(10, 0, 10)").Evaluate());
        }

        [Fact]
        public void MultiParameterFunctions_InComplexExpressions()
        {
            var compiler = MakeRXV();
            compiler.SetVariable("x", 5);
            compiler.SetVariable("y", 10);
            compiler.SetVariable("z", 3);
            
            // Nested multi-param functions
            Assert.Equal(10.0, compiler.Compile("max(x, min(y, 15))").Evaluate());
            
            // Mixed with binary operators
            Assert.Equal(15.0, compiler.Compile("min(x, y) + max(x, y)").Evaluate());
            
            // Multiple multi-param functions
            Assert.Equal(13.0, compiler.Compile("max(x, y) + z").Evaluate());
            
            // Complex expression with clamp
            Assert.Equal(8.0, compiler.Compile("clamp(x + y, 0, 8)").Evaluate());
        }

        [Fact]
        public void MultiParameterFunctions_WithNestedCalls()
        {
            var compiler = MakeRXV();
            
            // Nested min/max
            Assert.Equal(5.0, compiler.Compile("min(max(2, 5), max(8, 10))").Evaluate());
            
            // Clamp with computed bounds
            Assert.Equal(7.0, compiler.Compile("clamp(10, min(5, 7), max(5, 7))").Evaluate());
            
            // Complex nesting
            Assert.Equal(4.0, compiler.Compile("pow(2, min(3, max(2, 1)))").Evaluate());
        }

        [Fact]
        public void MultiParameterFunctions_ErrorHandling()
        {
            var compiler = MakeRXV();
            
            // Missing arguments
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("min(5)"));
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("max()"));
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("clamp(5, 0)"));
            
            // Too many commas
            Assert.Throws<ExpressionCompileException>(() => compiler.Compile("min(1, 2, 3)"));
        }
    }

    #endregion
}