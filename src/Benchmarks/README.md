# SmartFormat Benchmarks

Performance tests for SmartFormat, based on [BenchmarkDotNet](https://benchmarkdotnet.org).

The project makes it easy to see how performance changes between two versions. Each benchmark runs twice:

| Job             | SmartFormat used                                   |
|-----------------|----------------------------------------------------|
| `v<version>`    | A released **NuGet package** (the *baseline*)      |
| `current`       | The **current source code** (`..\SmartFormat`)     |

The summary table puts both jobs side by side. It shows the speed change (`Ratio`) and the memory change (`Alloc Ratio`) compared to the baseline.

## Running the benchmarks

Benchmarks **must** run in `Release` configuration. BenchmarkDotNet refuses to run non-optimized builds.

### Command line

Run these commands from the `src\Benchmarks` folder:

```
dotnet run -c Release -- [--baseline <version>|none] [BenchmarkDotNet arguments]
```

Everything after `--` goes to the benchmark application. The application handles `--baseline` itself and passes all other arguments to BenchmarkDotNet.

Examples:

```
# Interactive menu to select benchmarks
dotnet run -c Release

# All benchmarks: default baseline vs. current source
dotnet run -c Release -- --filter *

# Only the parser benchmarks, compared to v3.5.3
dotnet run -c Release -- --baseline 3.5.3 --filter *ParserBenchmarks*

# Current source only, without a baseline
dotnet run -c Release -- --baseline none --filter *

# List all available benchmarks without running them
dotnet run -c Release -- --list flat
```

### Visual Studio

1. Select the `Release` configuration.
2. Set `Benchmarks` as the startup project.
3. Optionally, add arguments under *Project Properties > Debug > Open debug launch profiles UI > Command line arguments*, for example `--filter *Indexed*`.
4. Start **without** debugging (`Ctrl+F5`).

## The `--baseline` argument

`--baseline` selects the SmartFormat version that serves as the reference for comparisons.

| Value                    | Effect                                                                 |
|--------------------------|------------------------------------------------------------------------|
| *(not set)*              | Uses `VersionComparisonConfig.DefaultBaseline` (currently `3.6.2`)     |
| `<version>`, e.g. `3.5.3`| Uses this exact version of the `SmartFormat` NuGet package as baseline |
| `none`                   | Runs only the `current` job, so there is no comparison                 |

You can also set the baseline with the `SMARTFORMAT_BASELINE` environment variable. The command line argument takes precedence.

```powershell
$env:SMARTFORMAT_BASELINE = "3.5.3"
dotnet run -c Release -- --filter *
```

### How it works

- For the baseline job, BenchmarkDotNet builds the benchmark project with the MSBuild property `/p:SmartFormatBaseline=<version>`.
- With this property set, `Benchmarks.csproj` uses a `PackageReference` to that exact NuGet version (`[<version>]`) instead of the `ProjectReference` to `..\SmartFormat`.
- The `current` job does not set the property, so it builds against the source code.
- The baseline must be a version **published on nuget.org**, or in another configured NuGet feed.

### Comparing two unreleased commits

`--baseline` only works with NuGet packages. To compare two arbitrary commits or branches, run the same benchmarks on each of them. Use `--baseline none` and export JSON to separate folders:

```
git checkout <commit-A>
dotnet run -c Release -- --baseline none --filter * --exporters json --artifacts C:\temp\bench-A

git checkout <commit-B>
dotnet run -c Release -- --baseline none --filter * --exporters json --artifacts C:\temp\bench-B
```

Then compare the results with the
[ResultsComparer](https://github.com/dotnet/performance/tree/main/src/tools/ResultsComparer) tool from `dotnet/performance`:

```
dotnet run -c Release -- --base C:\temp\bench-A --diff C:\temp\bench-B --threshold 3%
```

## The `--filter` argument

`--filter` is a BenchmarkDotNet argument. It selects benchmarks by glob patterns, which are matched against the **full name** `Namespace.Class.Method`, e.g. `SmartFormat.Benchmarks.FormatBenchmarks.Plural`.

| Filter                           | Selects                                          |
|----------------------------------|--------------------------------------------------|
| `*`                              | All benchmarks                                   |
| `*FormatBenchmarks*`             | All methods of the `FormatBenchmarks` class      |
| `*ParserBenchmarks.ParseFormat`  | One method (with all its `[Params]` values)      |
| `*Reflection*`                   | `Reflection` and `ReflectionPreParsed`           |
| `*Plural* *List*`                | Several patterns (separated by spaces) combined  |

Notes:
- Without `--filter`, an interactive selection menu appears.
- In `bash`/`zsh`, put patterns in quotes (`--filter '*'`), otherwise the shell expands them to file names. PowerShell and `cmd` don't need quotes.
- Use `--list flat` or `--list tree` to see all names you can filter on.
- Other useful BenchmarkDotNet arguments:
  - `--anyCategories <names>` selects benchmarks by `[BenchmarkCategory]`.
  - `--exporters json|markdown|html|csv` selects the report formats.
  - `--artifacts <path>` sets the output folder.

  Run `dotnet run -c Release -- --help` for the full list.
- Don't use `--job` (e.g. `--job short`) for comparisons. It **adds** a job instead of replacing the two configured jobs.

## Reading the results

Results are written to the console and to `BenchmarkDotNet.Artifacts\results`, which git ignores:

- `*-report-github.md`: Markdown table, ready for pull requests and issues
- `*-report-full.json`: All measurements, for tools like ResultsComparer
- `*-report.html`, `*-report.csv`

Example:

```
| Method  | Job     | Arguments                    | Mean     | Ratio        | Allocated | Alloc Ratio |
|-------- |-------- |----------------------------- |---------:|------------- |----------:|------------:|
| Indexed | current | Default                      | 796.5 ns | 1.00x slower |     792 B |  1.00x more |
| Indexed | v3.6.2  | /p:SmartFormatBaseline=3.6.2 | 794.2 ns |     baseline |     792 B |             |
```

- **Ratio**: speed of `current` relative to the baseline, e.g. `1.25x faster` or `1.10x slower`.
- **RatioSD**: standard deviation of the ratio. If it is about as large as the difference itself, the difference is probably noise.
- **Allocated / Alloc Ratio**: heap memory allocated per operation. This value is deterministic, so any change is a real change.
- **Gen0 / Gen1**: garbage collections per 1,000 operations.

Timing differences below about 5% are usually within the measurement noise, especially on laptops or shared CI runners. For reliable results:
- Close other applications.
- Use a power plan without CPU throttling.
- Repeat the run if the results are surprising.

## Extending the benchmarks

### Adding a benchmark method

Add a public method with the `[Benchmark]` attribute to an existing class:

```csharp
[Benchmark]
public string MyScenario() => _formatter.Format(Culture, "{0:my-format}", _myArgs);
```

### Adding a benchmark class

Any `public` class in this project with `[Benchmark]` methods is discovered automatically. Its benchmarks also run against the baseline and current versions.

```csharp
using BenchmarkDotNet.Attributes;

namespace SmartFormat.Benchmarks;

public class MyBenchmarks
{
    private SmartFormatter _formatter = null!;
    private object?[] _args = null!;

    [Params(1, 10, 100)]               // optional: run with different input sizes
    public int Count { get; set; }

    [GlobalSetup]                      // runs once per job/parameter, not measured
    public void Setup()
    {
        _formatter = Smart.CreateDefaultSmartFormat();
        _args = [Enumerable.Range(0, Count).ToArray()];
    }

    [Benchmark]
    public string FormatList() => _formatter.Format("{0:list:{}|, }", _args);
}
```

### Guidelines

- **Use only public API that also exists in the baseline version.** The same benchmark code is compiled against the NuGet package. If you use new API, the baseline job fails to build. In that case, run with `--baseline none` or with a baseline version that includes the API.
- **Keep setup work out of the measurement.** Create formatters, test data and argument arrays in `[GlobalSetup]`, and don't create them inside the `[Benchmark]` method.
- **Return the result** (e.g. the formatted `string`). Otherwise the JIT may remove the code as unused.
- **Use a fixed culture** (e.g. `CultureInfo.InvariantCulture`) to get reproducible results on all machines.
- **Pass arrays as a single argument** in an `object?[]` (e.g. `[myArray]`). If you pass them directly, the `params object?[]` overload treats the array elements as separate arguments.
- **Group related benchmarks** with `[BenchmarkCategory("...")]`, so they can be selected with `--anyCategories`.

### Updating the default baseline

After a new SmartFormat release is on nuget.org, update `DefaultBaseline` in `VersionComparisonConfig.cs`. Comparisons then default to the latest release.

## Project structure

| File                           | Purpose                                                              |
|--------------------------------|----------------------------------------------------------------------|
| `Program.cs`                   | Entry point; handles `--baseline`, forwards other args to BenchmarkDotNet |
| `VersionComparisonConfig.cs`   | Defines the baseline and current jobs, memory diagnoser, exporters, ratio style |
| `FormatBenchmarks.cs`          | End-to-end formatting scenarios (indexed, reflection, pre-parsed, dictionary, nested, plural, conditional, choose, list) |
| `ParserBenchmarks.cs`          | Parsing only, with templates of increasing complexity               |
| `Benchmarks.csproj`            | Switches between `ProjectReference` and the NuGet `PackageReference` |
| `Directory.Build.props`        | Prevents multi-targeting and signing for the projects that BenchmarkDotNet generates |
