using BenchmarkDotNet.Running;
using SmartFormat.Benchmarks;

// Usage: dotnet run -c Release -- [--baseline <version>|none] [BenchmarkDotNet args, e.g. --filter *]
var baseline = Environment.GetEnvironmentVariable("SMARTFORMAT_BASELINE") ?? VersionComparisonConfig.DefaultBaseline;
var bdnArgs = new List<string>();

for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--baseline" && i + 1 < args.Length)
    {
        baseline = args[++i];
        continue;
    }
    bdnArgs.Add(args[i]);
}

BenchmarkSwitcher
    .FromAssembly(typeof(VersionComparisonConfig).Assembly)
    .Run(bdnArgs.ToArray(), VersionComparisonConfig.Create(baseline));
