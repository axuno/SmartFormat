using System.Globalization;
using BenchmarkDotNet.Attributes;
using SmartFormat.Core.Parsing;

namespace SmartFormat.Benchmarks;

public class FormatBenchmarks
{
    private const string NamedTemplate = "{Name} lives in {Address.City}";
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    private SmartFormatter _formatter = null!;
    private Format _parsedNamed = null!;

    // Pre-allocated argument arrays, so only SmartFormat's own work is measured
    private object?[] _indexedArgs = null!;
    private object?[] _personArgs = null!;
    private object?[] _dictArgs = null!;
    private object?[] _countArgs = null!;
    private object?[] _listArgs = null!;

    [GlobalSetup]
    public void Setup()
    {
        _formatter = Smart.CreateDefaultSmartFormat();
        _parsedNamed = _formatter.Parser.ParseFormat(NamedTemplate);

        var person = new Person
        {
            Name = "Alice", Age = 42,
            Address = new Address { Street = "Main Street 1", City = "Berlin" }
        };

        _indexedArgs = ["Alice", 42];
        _personArgs = [person];
        _dictArgs = [new Dictionary<string, object?> { ["Name"] = "Alice", ["Count"] = 3 }];
        _countArgs = [5];
        _listArgs = [new[] { "apple", "banana", "cherry", "date" }];
    }

    [GlobalCleanup]
    public void Cleanup() => _parsedNamed.Dispose();

    [Benchmark]
    public string Indexed() => _formatter.Format(Culture, "{0} is {1} years old", _indexedArgs);

    [Benchmark]
    public string Reflection() => _formatter.Format(Culture, NamedTemplate, _personArgs);

    [Benchmark]
    public string ReflectionPreParsed() => _formatter.Format(Culture, _parsedNamed, _personArgs);

    [Benchmark]
    public string Dictionary() => _formatter.Format(Culture, "{Name} has {Count} items", _dictArgs);

    [Benchmark]
    public string Nested() => _formatter.Format(Culture, "{Name} lives at {Address:{Street}, {City}}", _personArgs);

    [Benchmark]
    public string Plural() => _formatter.Format(Culture, "There {0:plural(en):is|are} {0} {0:plural(en):item|items}", _countArgs);

    [Benchmark]
    public string Conditional() => _formatter.Format(Culture, "{0:cond:>10?Many|Few}", _countArgs);

    [Benchmark]
    public string Choose() => _formatter.Format(Culture, "{0:choose(1|2|3):one|two|three|other}", _countArgs);

    [Benchmark]
    public string List() => _formatter.Format(Culture, "{0:list:{}|, |, and }", _listArgs);
}

public sealed class Person
{
    public string Name { get; init; } = string.Empty;
    public int Age { get; init; }
    public Address Address { get; init; } = new();
}

public sealed class Address
{
    public string Street { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
}
