using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Reports;

namespace SmartFormat.Benchmarks;

/// <summary>
/// Runs each benchmark against a released NuGet version (baseline) and the current source code.
/// </summary>
public static class VersionComparisonConfig
{
    public const string DefaultBaseline = "3.6.2";

    public static IConfig Create(string? baselineVersion)
    {
        var config = DefaultConfig.Instance
            .AddDiagnoser(MemoryDiagnoser.Default)
            .AddExporter(JsonExporter.Full)
            .WithSummaryStyle(SummaryStyle.Default.WithRatioStyle(RatioStyle.Trend));

        if (!string.IsNullOrWhiteSpace(baselineVersion)
            && !baselineVersion.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            config = config.AddJob(Job.Default
                .WithMsBuildArguments($"/p:SmartFormatBaseline={baselineVersion}")
                .WithId($"v{baselineVersion}")
                .AsBaseline());
        }

        return config.AddJob(Job.Default.WithId("current"));
    }
}
