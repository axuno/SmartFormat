using BenchmarkDotNet.Attributes;
using SmartFormat.Core.Parsing;

namespace SmartFormat.Benchmarks;

public class ParserBenchmarks
{
    private static readonly Dictionary<string, string> Templates = new()
    {
        ["Literal"] = "No placeholders, just literal text of moderate length.",
        ["Simple"] = "{0} is {1} years old",
        ["Nested"] = "{Name} lives at {Address:{Street}, {City}}",
        ["Complex"] = "There {0:plural(en):is|are} {0} {0:plural(en):item|items}: {1:list:{}|, |, and }. {2:cond:>10?Many|Few}"
    };

    private Parser _parser = null!;
    private string _template = string.Empty;

    [Params("Literal", "Simple", "Nested", "Complex")]
    public string Template { get; set; } = "Simple";

    [GlobalSetup]
    public void Setup()
    {
        _parser = new Parser();
        _template = Templates[Template];
    }

    [Benchmark]
    public int ParseFormat()
    {
        using var format = _parser.ParseFormat(_template);
        return format.Items.Count;
    }
}
