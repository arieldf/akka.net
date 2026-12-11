#nullable enable
using System.Buffers;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Akka.Actor;
using Akka.Streams;
using Akka.Streams.Dsl;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
using var system = ActorSystem.Create("graph-probe", "akka.loglevel = OFF");
var materializer = system.Materializer();
var variant = args[0];
var round = args[1];

foreach (var width in new[] { 16, 256 })
{
    var values = Enumerable.Range(0, width + 511).ToArray();
    var source = Source.From(values).Sliding(width, 1);
    var expected = Enumerable.Range(0, 512).Sum(i => (long)(2 * i + width - 1));
    await Run($"sliding-{width}-512", () => source.RunAggregate(0L, (sum, window) =>
    {
        var list = (IImmutableList<int>)window;
        return sum + list[0] + list[^1];
    }, materializer), expected, 10);
}

foreach (var count in new[] { 100, 10_000 })
{
    var values = Enumerable.Range(0, count).ToArray();
    var source = Source.From(values);
    var expected = Hash(values);
    await Run($"seq-{count}", async () => Hash(await source.RunWith(Sink.Seq<int>(), materializer)),
        expected, count < 1000 ? 80 : 8);
}

foreach (var lines in new[] { 1, 4 })
{
    var paragraph = string.Join("\n", Enumerable.Repeat(new string('a', 80), lines)) + "\n\n";
    var data = new ReadOnlySequence<byte>(Encoding.ASCII.GetBytes(paragraph));
    var source = Source.From(Enumerable.Repeat(data, 512).ToArray())
        .Via(Framing.Delimiter("\n\n"u8.ToArray(), 1024));
    await Run($"delimiter-{lines}-lines-512", () =>
        source.RunAggregate(0L, (sum, frame) => sum + frame.Length, materializer),
        (paragraph.Length - 2) * 512L, 10);
}

await system.Terminate();

static long Hash(IEnumerable<int> values)
{
    var hash = 17L;
    foreach (var value in values)
        hash = unchecked(hash * 31 + value);
    return hash;
}

async Task Run(string name, Func<Task<long>> work, long expected, int repetitions)
{
    for (var i = 0; i < 8; i++)
        if (await work() != expected)
            throw new InvalidOperationException($"Wrong warmup result for {name}");
    var bytes = GC.GetTotalAllocatedBytes(true);
    var start = Stopwatch.GetTimestamp();
    for (var i = 0; i < repetitions; i++)
        if (await work() != expected)
            throw new InvalidOperationException($"Wrong result for {name}");
    var elapsed = Stopwatch.GetElapsedTime(start);
    var allocated = GC.GetTotalAllocatedBytes(true) - bytes;
    Console.WriteLine($"{variant}\t{round}\t{name}\t{repetitions}\t{elapsed.TotalMicroseconds / repetitions:F1}\t{allocated / (double)repetitions:F1}\t{expected}");
}
