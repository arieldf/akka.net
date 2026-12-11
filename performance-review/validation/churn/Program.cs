#nullable enable
using System.Diagnostics;
using System.Globalization;
using Akka.Routing;

const int selectionsPerRound = 32_768;
const int rounds = 12;
const int warmupBatch = 256;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var benchmark = new AdaptiveSelections { RouteeCount = 4, ReplaceEachCall = true };
var selected = new Routee[selectionsPerRound];
try
{
    benchmark.Setup();
    var warmupStart = Stopwatch.GetTimestamp();
    long warmupSelections = 0;
    do
    {
        Select(warmupBatch);
        warmupSelections += warmupBatch;
    }
    while (Stopwatch.GetElapsedTime(warmupStart) < TimeSpan.FromSeconds(4));
    var warmupSeconds = Stopwatch.GetElapsedTime(warmupStart).TotalSeconds;
    CheckSelections(warmupBatch);

    using var output = new StreamWriter(args[0]);
    output.WriteLine("pair,variant,round,selections,warmup_seconds,warmup_selections,ns_per_selection,bytes_per_selection");
    for (var round = 1; round <= rounds; round++)
    {
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        Select(selectionsPerRound);
        var elapsed = Stopwatch.GetElapsedTime(start);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
        CheckSelections(selectionsPerRound);
        output.WriteLine($"{args[1]},{args[2]},{round},{selectionsPerRound},{warmupSeconds:F4},{warmupSelections}," +
            $"{elapsed.TotalNanoseconds / selectionsPerRound:F2},{(double)allocated / selectionsPerRound:F2}");
    }
}
finally
{
    await benchmark.Stop();
}

void Select(int count)
{
    for (var i = 0; i < count; i++)
        selected[i] = benchmark.Current();
}

void CheckSelections(int count)
{
    // Next() alternates two disjoint groups. Every warmup and measured batch has an even length.
    for (var i = 0; i < count; i++)
    {
        var expectedGroup = i % 2 == 0 ? 'b' : 'a';
        if (selected[i] is not ActorRefRoutee routee || routee.Actor.Path.Name[0] != expectedGroup)
            throw new InvalidOperationException("Returned a routee outside the current group.");
    }
}
