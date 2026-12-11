#nullable enable
using Akka.Actor;
using Akka.Configuration;
using Akka.IO;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Perfolizer.Horology;
using BaselineDns = Akka.IO.SimpleDnsCache;
using CandidateDns = Experiments.SimpleDnsCache;
using BaselineScheduler = Akka.TestKit.TestScheduler;
using CandidateScheduler = Akka.Experiments.TestScheduler;

Checks.Run();
if (args.Contains("--check"))
    return;

var quick = args.Contains("--quick");
var config = ManualConfig.Create(DefaultConfig.Instance)
    .AddJob(Job.Default.WithToolchain(InProcessEmitToolchain.Instance)
        .WithWarmupCount(quick ? 2 : 3)
        .WithIterationCount(quick ? 3 : 7)
        .WithIterationTime(TimeInterval.FromMilliseconds(quick ? 50 : 150)));
BenchmarkSwitcher.FromAssembly(typeof(Checks).Assembly)
    .Run(args.Where(x => x != "--quick").ToArray(), config);

public sealed class CurrentClock : BaselineDns
{
    public long Tick;
    protected override long Clock() => Tick;
}

public sealed class ProposedClock : CandidateDns
{
    public long Tick;
    protected override long Clock() => Tick;
}

public static class Checks
{
    public static void Run()
    {
        var current = new CurrentClock();
        var proposed = new ProposedClock();
        VerifyDns(current.Put, current.Cached, current.CleanUp, now => current.Tick = now);
        VerifyDns(proposed.Put, proposed.Cached, proposed.CleanUp, now => proposed.Tick = now);

        var first = new BaselineScheduler(Config.Empty, null);
        var second = new CandidateScheduler(Config.Empty, null);
        VerifyScheduler(first.ScheduleOnce, first.Advance, first.ScheduleRepeatedly);
        VerifyScheduler(second.ScheduleOnce, second.Advance, second.ScheduleRepeatedly);
        Console.WriteLine("DNS expiry/renewal and scheduler ordering/reentrancy checks passed.");
    }

    private static void VerifyDns(Action<Dns.Resolved, long> put, Func<string, Dns.Resolved?> read,
        Action cleanup, Action<long> advance)
    {
        var a = new Dns.Resolved("a", null, null);
        var b = new Dns.Resolved("b", null, null);
        var c = new Dns.Resolved("c", null, null);
        var renewedA = new Dns.Resolved("a", null, null);
        put(a, 10);
        put(b, 10);
        put(c, 14);
        advance(5);
        put(renewedA, 15);
        cleanup();
        if (read("a") != renewedA || read("b") != b || read("c") != c)
            throw new Exception("A valid entry was lost");
        advance(10);
        cleanup();
        if (read("a") != renewedA || read("b") != null || read("c") != c)
            throw new Exception("Expired and renewed entries differ");
        advance(20);
        cleanup();
        advance(0); // cached entries would become visible again if cleanup left them behind
        if (read("a") != null || read("b") != null || read("c") != null)
            throw new Exception("Expired entries survived cleanup");

        Parallel.For(0, 32, i => put(new Dns.Resolved(i.ToString(), null, null), 15));
        for (var i = 0; i < 32; i++)
            if (read(i.ToString())?.Name != i.ToString())
                throw new Exception("A concurrent Put was lost");
    }

    private static void VerifyScheduler(Action<TimeSpan, Action> schedule, Action<TimeSpan> advance,
        Action<TimeSpan, TimeSpan, Action> repeat)
    {
        var trace = new List<int>();
        TimeSpan Tick(int n) => TimeSpan.FromTicks(n);
        schedule(Tick(5), () => trace.Add(5));
        schedule(Tick(2), () =>
        {
            trace.Add(2);
            schedule(Tick(0), () => trace.Add(3));
            advance(Tick(0));
        });
        schedule(Tick(2), () => trace.Add(4));
        schedule(Tick(1), () => trace.Add(1));
        advance(Tick(0));
        advance(Tick(2));
        advance(Tick(3));
        repeat(Tick(1), Tick(2), () => trace.Add(6));
        advance(Tick(1));
        advance(Tick(1));
        advance(Tick(1));
        if (!trace.SequenceEqual(new[] { 1, 2, 3, 4, 5, 6, 6 }))
            throw new Exception("FIFO, reentrant or repeating delivery differs");
        schedule(Tick(1), () => throw new ArithmeticException());
        schedule(Tick(2), () => trace.Add(7));
        try { advance(Tick(3)); } catch (ArithmeticException) { }
        advance(Tick(0));
        if (trace[^1] != 7)
            throw new Exception("An exception hid remaining due work");
    }
}

[MemoryDiagnoser]
public class DnsFill
{
    [Params(16, 1024)] public int Count { get; set; }
    private Dns.Resolved[] _answers = null!;

    [GlobalSetup]
    public void Setup() =>
        _answers = Enumerable.Range(0, Count).Select(i => new Dns.Resolved($"host-{i}", null, null)).ToArray();

    [Benchmark(Baseline = true)]
    public BaselineDns Current()
    {
        var cache = new BaselineDns();
        foreach (var answer in _answers)
            cache.Put(answer, int.MaxValue);
        return cache;
    }

    [Benchmark]
    public CandidateDns Candidate()
    {
        var cache = new CandidateDns();
        foreach (var answer in _answers)
            cache.Put(answer, int.MaxValue);
        return cache;
    }
}

[MemoryDiagnoser]
public class DnsHits
{
    [Params(16, 1024)] public int Count { get; set; }
    private string[] _keys = null!;
    private readonly BaselineDns _current = new();
    private readonly CandidateDns _candidate = new();

    [GlobalSetup]
    public void Setup()
    {
        _keys = Enumerable.Range(0, Count).Select(i => $"host-{i}").ToArray();
        foreach (var key in _keys)
        {
            var answer = new Dns.Resolved(key, null, null);
            _current.Put(answer, int.MaxValue);
            _candidate.Put(answer, int.MaxValue);
        }
    }

    [Benchmark(Baseline = true)]
    public int Current()
    {
        var hits = 0;
        foreach (var key in _keys)
            if (_current.Cached(key) != null)
                hits++;
        return hits;
    }

    [Benchmark]
    public int Candidate()
    {
        var hits = 0;
        foreach (var key in _keys)
            if (_candidate.Cached(key) != null)
                hits++;
        return hits;
    }
}

[MemoryDiagnoser]
public class TestClockIdle
{
    [Params(16, 1024)] public int Count { get; set; }
    private readonly BaselineScheduler _current = new(Config.Empty, null);
    private readonly CandidateScheduler _candidate = new(Config.Empty, null);
    private static readonly TimeSpan Step = TimeSpan.FromTicks(1);

    [GlobalSetup]
    public void Setup()
    {
        for (var i = 1; i <= Count; i++)
        {
            var future = TimeSpan.FromDays(1) + TimeSpan.FromTicks(i);
            _current.ScheduleOnce(future, static () => { });
            _candidate.ScheduleOnce(future, static () => { });
        }
    }

    [Benchmark(Baseline = true)] public void Current() => _current.Advance(Step);
    [Benchmark] public void Candidate() => _candidate.Advance(Step);
}

[MemoryDiagnoser]
public class TestClockDrain
{
    [Params(16, 1024)] public int Count { get; set; }

    [Benchmark(Baseline = true)]
    public int Current()
    {
        var scheduler = new BaselineScheduler(Config.Empty, null);
        var fired = 0;
        Action signal = () => fired++;
        for (var i = Count; i > 0; i--)
            scheduler.ScheduleOnce(TimeSpan.FromTicks(i), signal);
        scheduler.Advance(TimeSpan.FromTicks(Count));
        return fired;
    }

    [Benchmark]
    public int Candidate()
    {
        var scheduler = new CandidateScheduler(Config.Empty, null);
        var fired = 0;
        Action signal = () => fired++;
        for (var i = Count; i > 0; i--)
            scheduler.ScheduleOnce(TimeSpan.FromTicks(i), signal);
        scheduler.Advance(TimeSpan.FromTicks(Count));
        return fired;
    }
}
