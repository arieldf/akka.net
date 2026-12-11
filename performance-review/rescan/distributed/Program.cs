#nullable enable
using System.Collections.Immutable;
using Akka.Actor;
using Akka.Cluster;
using Akka.Cluster.Metrics.Serialization;
using Akka.DistributedData;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Perfolizer.Horology;
using Metric = Akka.Cluster.Metrics.Serialization.NodeMetrics.Types.Metric;

if (args.SequenceEqual(new[] { "verify" }))
{
    CounterWrites.Verify();
    MetricUpdates.Verify();
    var routing = new AdaptiveSelections { RouteeCount = 4 };
    try { routing.Setup(); }
    finally { await routing.Stop(); }
    Console.WriteLine("Counter, metric sample and adaptive routing equivalence checks passed.");
    return;
}
var config = ManualConfig.Create(DefaultConfig.Instance)
    .AddJob(Job.Default.WithToolchain(InProcessEmitToolchain.Instance)
        .WithWarmupCount(3).WithIterationCount(7).WithIterationTime(TimeInterval.FromMilliseconds(100)));
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);

[MemoryDiagnoser]
public class CounterWrites
{
    [Params(1, 16, 128)] public int ContributingNodes { get; set; }
    private UniqueAddress _local = null!;
    private GCounter _baseline = null!;
    private CandidateGCounter _candidate = null!;

    private static UniqueAddress Node(int i) => new(new Address("akka", "review", "localhost", 2552 + i), i);

    [GlobalSetup]
    public void Setup()
    {
        Verify();
        var state = Enumerable.Range(0, ContributingNodes).ToImmutableDictionary(Node, i => 53UL + (ulong)i);
        _baseline = new GCounter(state);
        _candidate = new CandidateGCounter(state);
        _local = Node(0);
    }

    [Benchmark(Baseline = true)] public GCounter Current() => _baseline.Increment(_local).ResetDelta();
    [Benchmark] public CandidateGCounter Candidate() => _candidate.Increment(_local).ResetDelta();

    internal static void Verify()
    {
        var first = Node(1);
        var second = Node(2);
        var third = Node(3);
        var current = new GCounter();
        var candidate = new CandidateGCounter();
        foreach (var (node, value) in new[] { (first, ulong.MaxValue), (second, 3UL), (first, 1UL), (third, 5UL), (third, 0UL) })
        {
            var prev = candidate;
            current = current.Increment(node, value);
            candidate = candidate.Increment(node, value);
            Check(current, candidate);
            if (value == 0 && !ReferenceEquals(prev, candidate)) throw new InvalidOperationException("Zero increment changed object.");
        }
        var divergent = new GCounter().Increment(first, 4).Increment(second, 99);
        var divergentCandidate = new CandidateGCounter().Increment(first, 4).Increment(second, 99);
        Check(current.MergeDelta(divergent.Delta), candidate.MergeDelta(divergentCandidate.Delta));
        current = current.ResetDelta();
        candidate = candidate.ResetDelta();
        Check(current, candidate);
        if (!ReferenceEquals(candidate, candidate.ResetDelta())) throw new InvalidOperationException("Empty delta changed object.");
        Check(current.Prune(second, first), candidate.Prune(second, first));
        Check(current.PruningCleanup(third), candidate.PruningCleanup(third));
    }

    private static void Check(GCounter current, CandidateGCounter candidate)
    {
        if (current.Value != candidate.Value || current.State.Count != candidate.State.Count
            || !current.State.All(pair => candidate.State.TryGetValue(pair.Key, out var v) && v == pair.Value)
            || (current.Delta is null) != (candidate.Delta is null))
            throw new InvalidOperationException("Counter mismatch.");
        if (current.Delta is not null) Check(current.Delta, candidate.Delta!);
    }
}

[MemoryDiagnoser]
public class MetricUpdates
{
    [Params(6, 32, 128)] public int MetricCount { get; set; }
    private static readonly Address Local = new("akka", "review", "localhost", 2552);
    private NodeMetrics _current = null!;
    private NodeMetrics _latest = null!;

    private static NodeMetrics Sample(int start, int count, long timestamp, int value)
    {
        var metrics = Enumerable.Range(start, count).Select(i => i % 3 == 0
            ? Metric.Create($"metric-{i}", value + i).Value
            : Metric.Create($"metric-{i}", value + i, 0.3).Value);
        return new NodeMetrics(Local, timestamp, metrics);
    }

    [GlobalSetup]
    public void Setup()
    {
        Verify();
        _current = Sample(0, MetricCount, 1, 10);
        _latest = Sample(0, MetricCount, 2, 50);
    }

    [Benchmark(Baseline = true)] public NodeMetrics Current() => _current.Update(_latest);
    [Benchmark] public NodeMetrics Candidate() => IndexedUpdate(_current, _latest);

    private static NodeMetrics IndexedUpdate(NodeMetrics self, NodeMetrics that)
    {
        if (!self.Address.Equals(that.Address))
            throw new ArgumentException($"merge only allowed for same address, {self.Address} != {that.Address}", nameof(that));
        var (latest, current) = self.Timestamp >= that.Timestamp ? (self, that) : (that, self);
        var updated = new List<Metric>();
        foreach (var sample in latest.Metrics)
        {
            if (current.Metrics.TryGetValue(sample, out var previous))
                updated.Add(previous + sample);
        }
        return new NodeMetrics(self.Address, latest.Timestamp, updated.Union(latest.Metrics).Union(current.Metrics));
    }

    internal static void Verify()
    {
        foreach (var (start, count) in new[] { (0, 0), (0, 6), (3, 6), (15, 4) })
        foreach (var t in new[] { 1, 2, 3 })
        {
            var self = Sample(0, 6, 2, 10);
            var that = Sample(start, count, t, 50);
            var baseline = self.Update(that);
            var candidate = IndexedUpdate(self, that);
            if (baseline.Timestamp != candidate.Timestamp || !baseline.Address.Equals(candidate.Address)
                || baseline.Metrics.Count != candidate.Metrics.Count)
                throw new InvalidOperationException("Sample mismatch.");
            foreach (var metric in baseline.Metrics)
            {
                if (!candidate.Metrics.TryGetValue(metric, out var result) || result.Value.DoubleValue != metric.Value.DoubleValue
                    || !result.Average.Equals(metric.Average))
                    throw new InvalidOperationException("Metric mismatch.");
            }
        }
        var a = Sample(0, 2, 1, 10);
        var b = new NodeMetrics(new Address("akka", "other"), 2, a.Metrics);
        try { IndexedUpdate(a, b); }
        catch (ArgumentException e) when (e.ParamName == "that") { return; }
        throw new InvalidOperationException("Cross-address merge was allowed.");
    }
}
