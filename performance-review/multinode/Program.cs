#nullable enable
using System.Diagnostics;
using System.Globalization;
using Akka.Actor;
using Baseline = Akka.MultiNode.TestAdapter.Internal.Sinks.TimelineLogCollectorActor;
using Candidate = ProbeVariant.TimelineLogCollectorActor;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
using var system = ActorSystem.Create("timeline-probe", "akka.loglevel = OFF");
var lines = Enumerable.Range(0, 2000)
    .Select(i => $"[INFO][2026-12-11T12:00:00.000Z][akka://suite/user/worker] Processed element {i}")
    .ToArray();
var node = new Baseline.NodeInfo(1, "first", "net10.0", "sample");
var candidateNode = new Candidate.NodeInfo(1, "first", "net10.0", "sample");
var originals = lines.Select(line => new Baseline.LogMessage(node, line)).ToArray();
var alternatives = lines.Select(line => new Candidate.LogMessage(candidateNode, line)).ToArray();
var expected = lines.Select(line => $"[Node #1(first)]{line}").Order(StringComparer.Ordinal).ToArray();

Console.WriteLine("round\tvariant\tlines\tms\tallocated_bytes");
for (int round = -2; round < 9; round++)
{
    for (int arm = 0; arm < 2; arm++)
    {
        var current = (round + arm) % 2 == 0;
        var bytes = GC.GetTotalAllocatedBytes(true);
        var start = Stopwatch.GetTimestamp();
        var actor = current
            ? system.ActorOf(Props.Create(() => new Baseline(false)))
            : system.ActorOf(Props.Create(() => new Candidate(false)));
        foreach (var message in current ? (object[])originals : alternatives)
            actor.Tell(message);
        var result = await actor.Ask<string[]>(current ? new Baseline.GetLog() : new Candidate.GetLog(), TimeSpan.FromSeconds(30));
        var elapsed = Stopwatch.GetElapsedTime(start);
        var allocated = GC.GetTotalAllocatedBytes(true) - bytes;
        if (!result.Order(StringComparer.Ordinal).SequenceEqual(expected))
            throw new InvalidOperationException("Unexpected timeline contents");
        system.Stop(actor);
        if (round >= 0)
            Console.WriteLine($"{round + 1}\t{(current ? "baseline" : "candidate")}\t{lines.Length}\t{elapsed.TotalMilliseconds:F3}\t{allocated}");
    }
}
await system.Terminate();
