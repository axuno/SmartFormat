using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartFormat.Core.Formatting;
using SmartFormat.Core.Settings;
using SmartFormat.Extensions;
using SmartFormat.Tests.TestUtils;

namespace SmartFormat.Tests.Extensions;

[TestFixture]
public class ListFormatterTests
{
    private static object[] GetArgs()
    {
        var args = new object[] {
            "ABCDE".ToCharArray(),
            "One|Two|Three|Four|Five".Split('|'),
            TestFactory.GetPerson().Friends,
            "1/1/2000|10/10/2010|5/5/5555".Split('|').Select(s=>DateTime.ParseExact(s,"M/d/yyyy", new CultureInfo("en-US"))),
            new []{1,2,3,4,5},
        };
        return args;
    }

    [Test]
    public void Simple_List()
    {
        var smart = Smart.CreateDefaultSmartFormat();
        var items = new[] { "one", "two", "three" };
        // Important: You cannot use "items" as an indexed parameter directly,
        // as it would be used as arg0="one", arg1="two", arg2="three"
        var result = smart.Format("{0:list:{}|, |, and }", (System.Collections.IList) items);
        Assert.That(result, Is.EqualTo("one, two, and three"));
    }

    [Test]
    public void Simple_List_Changed_SplitChar()
    {
        var smart = Smart.CreateDefaultSmartFormat();
        // Set SplitChar from | to ~, so we can use | for the output string
        smart.GetFormatterExtension<ListFormatter>()!.SplitChar = '~';
        var items = new[] { "one", "two", "three" };
        var result = smart.Format("{0:list:{}~|~|}", (System.Collections.IList) items);
        Assert.That(result, Is.EqualTo("one|two|three"));
    }

    [Test]
    public void Empty_List()
    {
        var smart = Smart.CreateDefaultSmartFormat();
        var items = Array.Empty<string>();
        var result = smart.Format("{0:list:{}|, |, and }", new object[] { items });
        Assert.That(result, Is.EqualTo(string.Empty));
    }

    [Test]
    public void Null_List()
    {
        var smart = Smart.CreateDefaultSmartFormat();
        var result = smart.Format("{TheList?:list:{}|, |, and }", new { TheList = default(object)});
        Assert.That(result, Is.EqualTo(string.Empty));
    }

    [Test]
    public void Enumerable_With_SelectorName_Index_Is_Recognized()
    {
        var smart = Smart.CreateDefaultSmartFormat();
        var objects = new object[]
        {
            new { Content = "Content A" },
            new { Content = "Content B" }
        };

        // Linq Select returns an IEnumerable.
        // "Index" selector should be recognized even when the argument is not an IList
        var result = smart.Format("{0:{Content} with Index {Index}|, }", objects.Select(x => x));
        Assert.That(result, Is.EqualTo("Content A with Index 0, Content B with Index 1"));
    }

    [Test]
    public void List_of_anonymous_types_and_enumerables()
    {
        var data = new[]
        {
            new { Name = "Person A", Gender = "M" },
            new { Name = "Person B", Gender = "F" },
            new { Name = "Person C", Gender = "M" }
        };

        var model = new
        {
            Persons = data.Where(p => p.Gender == "M")
        };
            
        var smart = Smart.CreateDefaultSmartFormat(new SmartSettings
        {
            StringFormatCompatibility = false, // mandatory for this test case because of consecutive curly braces
            Formatter = new FormatterSettings {ErrorAction = FormatErrorAction.ThrowError},
            Parser = new ParserSettings {ErrorAction = ParseErrorAction.ThrowError}
        });

        var result = smart.Format("{0:list:{Name}|, |, and }", new object[] { data }); // Person A, Person B, and Person C
        Assert.That(result, Is.EqualTo("Person A, Person B, and Person C"));
        result = smart.Format("{0:list:{Name}|, |, and }", model.Persons);  // Person A, and Person C
        Assert.That(result, Is.EqualTo("Person A, and Person C"));
        result = smart.Format("{0:list:{Name}|, |, and }", data.Where(p => p.Gender == "F"));  // Person B
        Assert.That(result, Is.EqualTo("Person B"));
        result = smart.Format("{0:{Persons:list:{Name}|, }}", model); // Person A, and Person C
        Assert.That(result, Is.EqualTo("Person A, Person C"));
    }

    [TestCase("{4:list}", "System.Int32[]")]
    [TestCase("{4:list:|}","12345")]
    [TestCase("{4:list:00|}","0102030405")]
    [TestCase("{4:list:|,}","1,2,3,4,5")]
    [TestCase("{4:list:|, |, and }","1, 2, 3, 4, and 5")]
    [TestCase("{4:list:N2|, |, and }","1.00, 2.00, 3.00, 4.00, and 5.00")]
    public void FormatTest(string format, string expected)
    {
        var smart = Smart.CreateDefaultSmartFormat();
        var args = GetArgs();
        smart.Test(new[] {format}, args, new[] {expected});

    }

    [TestCase(true, ", ", "John, Mary and Amy")]
    [TestCase(false, ", ", "John, Mary nor Amy")]
    public void NestedFormatSpacers(bool isAnd, string split, string expected)
    {
        var smart = Smart.CreateDefaultSmartFormat();
        var args = new {
            Names = new[] { "John", "Mary", "Amy" },
            IsAnd = isAnd, // true or false
            Split = split // comma as list separator
        };

        Assert.Multiple(() =>
        {
            Assert.That(smart.Format("{0:list:{}|{1}| {2} }", args.Names, args.Split, args.IsAnd ? "and" : "nor"), Is.EqualTo(expected));
            Assert.That(smart.Format("{Names:list:{}|{Split}| {IsAnd:and|nor} }", args), Is.EqualTo(expected));
        });
    }

    [TestCase("{0:list:{}-|}", "A-B-C-D-E-")]
    [TestCase("{0:list:{}|-}", "A-B-C-D-E")]
    [TestCase("{0:list:{}|-|+}", "A-B-C-D+E")]
    [TestCase("{0:list:({})|, |, and }", "(A), (B), (C), (D), and (E)")]
    public void NestedFormatTest(string format, string expected)
    {
        var smart = Smart.CreateDefaultSmartFormat();
        var args = GetArgs();
        smart.Test(new[] {format}, args, new[] {expected});
    }
    [TestCase("{2:list:{:{FirstName}}|, }", "Jim, Pam, Dwight")]
    [TestCase("{3:list:{:d:M/d/yyyy} |}", "1/1/2000 10/10/2010 5/5/5555 ")] // use the default formatter ("d") for nested dates
    [TestCase("{2:list:{:{FirstName}'s friends: {Friends:list:{FirstName}|, }}|; }", "Jim's friends: Dwight, Michael; Pam's friends: Dwight, Michael; Dwight's friends: Michael")]
    public void NestedArraysTest(string format, string expected)
    {
        var smart = Smart.CreateDefaultSmartFormat();
        var args = GetArgs();
        smart.Test(new[] {format}, args, new[] {expected});
    }

    [Test, Description("Format a list of lists")]
    public void List_Of_Lists_With_Element_Format()
    {
        var data = new List<int[]> {
            new[] { 1, 2, 3 },
            new[] { 4, 5, 6 },
            new[] { 7, 8, 9 }
        };

        var formatter = new SmartFormatter()
            .AddExtensions(new ListFormatter(), new DefaultSource())
            .AddExtensions(new DefaultFormatter());

        var expected = "001, 002, 003\n" + "004, 005, 006\n" + "007, 008, 009";
        var result = formatter.Format("{0:list:{:list:{:000}|, |, }|\n|\n}", data);
        //                                   |       |        | |       |      |
        //                                   |       |  element format  |      |
        //                                   |       |___ inner list ___|      |
        //                                   |___________ outer list __________|
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    [SetCulture("ar-SA")]
    public void Rejects_Negative_List_Index()
    {
        var smart = Smart.CreateDefaultSmartFormat();
        Assert.That(() => smart.Format("{Items.[-1]}", new { Items = new[] { "first" } }),
            Throws.TypeOf<FormattingException>().And.Message.Contains("selector named \"-1\""));
    }

    [Test]
    [SetCulture("ar-SA")]
    public void Parses_Signed_Zero_List_Index()
    {
        var smart = Smart.CreateDefaultSmartFormat();
        Assert.That(smart.Format("{Items[-0]}", new { Items = new[] { "first" } }), Is.EqualTo("first"));
    }

    [Test]
    [SetCulture("en-US")]
    public void WithThreadPool_ShouldNotMixUpCollectionIndex()
    {
        var savedMode = ThreadSafeMode.SwitchOn();
            
        const string format = "wheres-Index={Index} - List: {0:{}| and }";
        const string expected = "wheres-Index=-1 - List: test1 and test2";

        // The same variable will be access from different threads
        var wheres = new List<string>{"test1", "test2"};
        var tasks = new List<Task<string>>();

        for (var i = 0; i < 10; ++i)
        {
            tasks.Add(Task.Factory.StartNew(val =>
            {
                Task.Delay(5 * (int) (val ?? 100)).Wait();
                var smart = new SmartFormatter()
                    .AddExtensions(new StringSource(), new ListFormatter(), new DefaultSource())
                    .AddExtensions(new DefaultFormatter());
                var ret = smart.Format(CultureInfo.InvariantCulture, format, wheres);

                Task.Delay(5 * (int) (val ?? 100)).Wait();
                return ret;
            }, i));
        }

        foreach (var t in tasks)
        {
            // Note: Using "[ThreadStatic] private static int CollectionIndex", the result will be as expected only with the first task
            if (expected == t.Result)
                Console.WriteLine(@"Task {0} passed.", t.AsyncState);
                
            Assert.That(t.Result, Is.EqualTo(expected));
        }

        // Restore thread safety
        ThreadSafeMode.SwitchTo(savedMode);
    }

    [TestCase("{0:list:{} = {Index}|, }", "A = 0, B = 1, C = 2, D = 3, E = 4")] // Index holds the current index of the iteration
    [TestCase("{1:list:{Index}: {ToCharArray:list:{} = {Index}|, }|; }", "0: O = 0, n = 1, e = 2; 1: T = 0, w = 1, o = 2; 2: T = 0, h = 1, r = 2, e = 3, e = 4; 3: F = 0, o = 1, u = 2, r = 3; 4: F = 0, i = 1, v = 2, e = 3")] // Index can be nested, ToCharArray() requires StringSource or ReflectionSource
    [TestCase("{0:list:{} = {1.Index}|, }", "A = One, B = Two, C = Three, D = Four, E = Five")] // Index is used to synchronize 2 lists
    [TestCase("{Index}", "-1")] // Index can be used out-of-context, but should always be -1
    public void TestIndex(string format, string expected)
    {
        var smart = Smart.CreateDefaultSmartFormat();
        var args = GetArgs();
        smart.Test(new[] {format}, args, new[] {expected});
    }

    [Test]
    public void Objects_Implementing_IList_Are_Processed()
    {
        var items = new[] { "one", "two", "three" };

        var formatter = new SmartFormatter()
            .AddExtensions(new ListFormatter(), new DefaultSource())
            .AddExtensions(new DefaultFormatter());

        Assert.That(formatter.Format("{0:list:{}|, |, and }", new object[] { items }), Is.EqualTo("one, two, and three"));
    }

    [Test]
    public void Objects_Not_Implementing_IList_Are_Not_Processed()
    {
        var smart = Smart.CreateDefaultSmartFormat();
        Assert.That(() => smart.Format("{0:list:{}|, |, and }", "not a list"),
            Throws.Exception.TypeOf<FormattingException>().And.Message
                .Contains("IEnumerable"));
    }

    [TestCase("one", "one")]
    [TestCase(null, "")]
    public void Should_Return_Indexed_List_Element(string? listElement, string expected)
    {
        var smart = new SmartFormatter();
        smart.AddExtensions(new ListFormatter(), new DefaultSource(), new ReflectionSource());
        smart.AddExtensions(new DefaultFormatter());
            
        var numbers = new List<string?> {"dummy", listElement};

        var data = new {Numbers = numbers};
        var indexResult1 = smart.Format(">{Numbers.1}<", data); // index method 1
        var indexResult2 = smart.Format(">{Numbers[1]}<", data); // index method 2
        Assert.Multiple(() =>
        {
            Assert.That(indexResult1, Is.EqualTo($">{expected}<"));
            Assert.That(indexResult2, Is.EqualTo($">{expected}<"));
        });
    }

    [Test]
    public void Null_IList_Nullable_Should_Return_Null()
    {
        var smart = new SmartFormatter()
            .AddExtensions(new ListFormatter(), new DefaultSource(), new ReflectionSource())
            .AddExtensions(new DefaultFormatter());
            
        var data = new {Numbers = default(IList<object>?)};
        // Numbers are marked as nullable
        var indexResult1 = smart.Format(">{Numbers?.0}<", data); // index method 1
        var indexResult2 = smart.Format(">{Numbers?[0]}<", data); // index method 2

        Assert.Multiple(() =>
        {
            Assert.That(indexResult1, Is.EqualTo("><"));
            Assert.That(indexResult2, Is.EqualTo("><"));
        });
    }

    [Test]
    public void Null_IList_Not_Nullable_Should_Throw()
    {
        var smart = new SmartFormatter()
            .AddExtensions(new ListFormatter(), new DefaultSource(), new ReflectionSource())
            .AddExtensions(new DefaultFormatter());
            
        var data = new {Numbers = default(IList<object>?)};

        // Numbers are NOT marked as nullable
        Assert.That(() => smart.Format(">{Numbers.0}<", data),
            Throws.Exception.TypeOf<FormattingException>().And.Message
                .Contains("{Numbers.0}"));
        Assert.That(() => smart.Format(">{Numbers[0]}<", data),
            Throws.Exception.TypeOf<FormattingException>().And.Message
                .Contains("{Numbers[0]}"));
    }

    [Test]
    public void Parallel_ListFormatter()
    {
        // Switch to thread safety - otherwise the test would throw an InvalidOperationException
        var savedMode = ThreadSafeMode.SwitchOn();

        var results = new ConcurrentDictionary<long, string>();
        var threadIds = new ConcurrentDictionary<int, int>();
        var options = new ParallelOptions { MaxDegreeOfParallelism = 100 };
        long resultCounter = 0;

        // One instance for all threads
        var smart = new SmartFormatter().AddExtensions(new DefaultSource())
            .AddExtensions(new DefaultFormatter(), new ListFormatter());

        Assert.That(code: () =>
            Parallel.For(0L, 1000, options, (i, loopState) =>
            {
                // register unique thread ids
                threadIds.TryAdd(Environment.CurrentManagedThreadId, Environment.CurrentManagedThreadId);

                // Re-use the same SmartFormatter instance, where the Format method is thread-safe.
                results.TryAdd(i, smart.Format("{0:D3} {1:list:{}|-}", i, new[] { 1, 2, 3 }));
                Interlocked.Increment(ref resultCounter);
            }), Throws.Nothing);

        var sortedResult = results.OrderBy(r => r.Value).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(threadIds, Has.Count.AtLeast(2)); // otherwise the test is not significant
            Assert.That(results, Has.Count.EqualTo(resultCounter));
            for (var i = 0; i < resultCounter; i++)
            {
                Assert.That(sortedResult[i].Value, Is.EqualTo(i.ToString("D3") + " 1-2-3"));
            }
        });

        // Restore to saved value
        ThreadSafeMode.SwitchTo(savedMode);
    }
}
