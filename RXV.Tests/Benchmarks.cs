using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

namespace RXV.Tests;

[MemoryDiagnoser]
[RankColumn]
public class MaxFunctionBenchmark
{
    private RXVInstance _compiler = null!;
    private CompiledExpression _maxExpression = null!;
    private double _a;
    private double _b;

    [GlobalSetup]
    public void Setup()
    {
        _compiler = new RXVInstance(new NamedIdRegistry("benchmark"));
        _a = 10.0;
        _b = 20.0;
        _compiler.SetVariable("a", _a);
        _compiler.SetVariable("b", _b);
        _maxExpression = _compiler.Compile("max(a, b)");
    }

    [Benchmark(Baseline = true)]
    public double NativeCode()
    {
        return Math.Max(_a, _b);
    }

    [Benchmark]
    public double CompiledExpression()
    {
        return _maxExpression.Evaluate();
    }
}

[MemoryDiagnoser]
[RankColumn]
public class PowFunctionBenchmark
{
    private RXVInstance _compiler = null!;
    private CompiledExpression _powExpression = null!;
    private double _a;
    private double _b;

    [GlobalSetup]
    public void Setup()
    {
        _compiler = new RXVInstance(new NamedIdRegistry("benchmark"));
        _a = 2.0;
        _b = 3.0;
        _compiler.SetVariable("a", _a);
        _compiler.SetVariable("b", _b);
        _powExpression = _compiler.Compile("pow(a, b)");
    }

    [Benchmark(Baseline = true)]
    public double NativeCode()
    {
        return Math.Pow(_a, _b);
    }

    [Benchmark]
    public double CompiledExpression()
    {
        return _powExpression.Evaluate();
    }
}

[MemoryDiagnoser]
[RankColumn]
public class ComplexExpressionBenchmark
{
    private RXVInstance _compiler = null!;
    private CompiledExpression _complexExpression = null!;
    
    // Variables for computation
    private double _baseDmg;
    private double _atk;
    private double _atkMod;
    private double _critMult;
    private double _critFlag;

    [GlobalSetup]
    public void Setup()
    {
        _compiler = new RXVInstance(new NamedIdRegistry("benchmark"));
        
        // Setup values
        _baseDmg = 50.0;
        _atk = 100.0;
        _atkMod = 0.5;
        _critMult = 2.0;
        _critFlag = 1.0; // Assuming crit happens for benchmark
        
        // Setup variables in compiler
        _compiler.SetVariable("BASE_DMG", _baseDmg);
        _compiler.SetVariable("ATK", _atk);
        _compiler.SetVariable("ATK_MOD", _atkMod);
        _compiler.SetVariable("CRIT_MULT", _critMult);
        _compiler.SetVariable("CRIT_FLAG", _critFlag);
        
        // Compile the complex expression
        _complexExpression = _compiler.Compile("(BASE_DMG + ATK) * (1 + ATK_MOD) * (1 + CRIT_FLAG * (CRIT_MULT - 1))");
    }

    [Benchmark(Baseline = true)]
    public double NativeCode()
    {
        // Direct C# computation: (BASE_DMG + ATK) * (1 + ATK_MOD) * (1 + CRIT_FLAG * (CRIT_MULT - 1))
        return (_baseDmg + _atk) * (1.0 + _atkMod) * (1.0 + _critFlag * (_critMult - 1.0));
    }

    [Benchmark]
    public double CompiledExpression()
    {
        return _complexExpression.Evaluate();
    }
}

/// <summary>
/// Additional benchmark showing the overhead of variable lookups with DoNotCache
/// </summary>
[MemoryDiagnoser]
[RankColumn]
public class ComplexExpressionWithRandomBenchmark
{
    private RXVInstance _compiler = null!;
    private CompiledExpression _complexExpression = null!;
    private Random _random = null!;
    
    // Variables for computation
    private double _baseDmg;
    private double _atk;
    private double _atkMod;
    private double _critMult;
    private double _critChance;

    [GlobalSetup]
    public void Setup()
    {
        _compiler = new RXVInstance(new NamedIdRegistry("benchmark"));
        _random = new Random(42); // Fixed seed for reproducibility
        
        // Setup values
        _baseDmg = 50.0;
        _atk = 100.0;
        _atkMod = 0.5;
        _critMult = 2.0;
        _critChance = 1.0; // 100% crit for benchmark
        
        // Setup variables in compiler
        _compiler.SetVariable("BASE_DMG", _baseDmg);
        _compiler.SetVariable("ATK", _atk);
        _compiler.SetVariable("ATK_MOD", _atkMod);
        _compiler.SetVariable("CRIT_MULT", _critMult);
        _compiler.SetVariable("CRIT_CHANCE", _critChance);
        
        // Setup the CRIT_FLAG expression with DoNotCache (similar to test)
        _compiler.SetExpression("CRIT_FLAG", "step((1-CRIT_CHANCE), rand01())", 
            new ExpressionConfig { DoNotCache = true });
        
        // Compile the complex expression
        _complexExpression = _compiler.Compile("(BASE_DMG + ATK) * (1 + ATK_MOD) * (1 + CRIT_FLAG * (CRIT_MULT - 1))");
    }

    [Benchmark(Baseline = true)]
    public double NativeCode()
    {
        // Direct C# computation with random crit check
        var rand = _random.NextDouble();
        var critFlag = (1.0 - _critChance) <= rand ? 1.0 : 0.0;
        return (_baseDmg + _atk) * (1.0 + _atkMod) * (1.0 + critFlag * (_critMult - 1.0));
    }

    [Benchmark]
    public double CompiledExpression()
    {
        return _complexExpression.Evaluate();
    }
}


