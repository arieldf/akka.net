#nullable enable
using System.Collections.Immutable;
using Akka.Actor;
using Akka.Cluster.Metrics;
using Akka.Cluster.Metrics.Events;
using Akka.Cluster.Metrics.Serialization;
using Akka.Configuration;
using Akka.Routing;
using BenchmarkDotNet.Attributes;
using Metric = Akka.Cluster.Metrics.Serialization.NodeMetrics.Types.Metric;

[MemoryDiagnoser]
public class AdaptiveSelections
{
    private sealed class Ref(Address address, string name) : MinimalActorRef
    {
        public override ActorPath Path { get; } = new RootActorPath(address) / name;
        public override IActorRefProvider Provider => throw new NotSupportedException();
    }

    private sealed class ExternalSelector(Address address) : IMetricsSelector
    {
        public int Weight { get; set; } = 1;
        public IImmutableDictionary<Address, int> Weights(IImmutableSet<NodeMetrics> metrics)
            => ImmutableDictionary<Address, int>.Empty.Add(address, Weight);
    }

    [Params(4, 64)] public int RouteeCount { get; set; }
    [Params(false, true)] public bool ReplaceEachCall { get; set; }
    private ActorSystem? _system;
    private AdaptiveLoadBalancingRoutingLogic _baseline = null!;
    private CandidateAdaptiveLogic _candidate = null!;
    private Routee[] _first = null!;
    private Routee[] _second = null!;
    private bool _alternate;

    private static Address AddressFor(int i) => new("akka.tcp", "routees", "127.0.0.1", 10240 + i % 4);

    private static NodeMetrics Cpu(Address address, double utilisation) => new(address, 1, new[] {
        Metric.Create(StandardMetrics.CpuProcessUsage, utilisation).Value,
        Metric.Create(StandardMetrics.CpuTotalUsage, utilisation).Value,
        Metric.Create(StandardMetrics.Processors, 4).Value
    });

    [GlobalSetup]
    public void Setup()
    {
        var name = "route-review-" + Guid.NewGuid().ToString("N");
        var config = ConfigurationFactory.ParseString($$"""
            akka.actor.provider = cluster
            akka.loglevel = WARNING
            akka.log-dead-letters = 0
            akka.remote.artery.enabled = off
            akka.remote.enabled-transports = ["akka.remote.test"]
            akka.remote.test {
                transport-class = "Akka.Remote.Transport.TestTransport, Akka.Remote"
                applied-adapters = []
                scheme-identifier = test
                local-address = "test://{{name}}@localhost:9980"
                registry-key = "{{name}}"
            }
            """);
        _system = ActorSystem.Create(name, config);
        _first = Enumerable.Range(0, RouteeCount).Select(i => (Routee)new ActorRefRoutee(new Ref(AddressFor(i), "a-" + i))).ToArray();
        _second = Enumerable.Range(0, RouteeCount).Select(i => (Routee)new ActorRefRoutee(new Ref(AddressFor(i), "b-" + i))).ToArray();
        _baseline = new AdaptiveLoadBalancingRoutingLogic(_system);
        _candidate = new CandidateAdaptiveLogic(_system);
        Verify(_system);
        var initial = new ClusterMetricsChanged(Enumerable.Range(0, 4).Select(i => Cpu(AddressFor(i), i * 0.2)).ToImmutableHashSet());
        _baseline.MetricsChanged(initial);
        _candidate.MetricsChanged(initial);
        _baseline.Select("", _first);
        _candidate.Select("", _first);
    }

    private static void Verify(ActorSystem system)
    {
        var current = new AdaptiveLoadBalancingRoutingLogic(system, CpuMetricsSelector.Instance);
        var candidate = new CandidateAdaptiveLogic(system, CpuMetricsSelector.Instance);
        var address = AddressFor(0);
        var actor = new Ref(address, "one");
        var list = new Routee[] { new ActorRefRoutee(actor) };
        void Expect(Routee expected)
        {
            if (!ReferenceEquals(current.Select("", list), expected) || !ReferenceEquals(candidate.Select("", list), expected))
                throw new InvalidOperationException("Selected a stale or ineligible routee.");
        }
        void SetLoad(double load)
        {
            var change = new ClusterMetricsChanged(ImmutableHashSet.Create(Cpu(address, load)));
            current.MetricsChanged(change);
            candidate.MetricsChanged(change);
        }
        SetLoad(0.25);
        Expect(list[0]);
        list[0] = new ActorRefRoutee(actor); // Equals the old wrapper but must return the new instance.
        Expect(list[0]);
        SetLoad(1);
        Expect(Routee.NoRoutee);
        SetLoad(0.75);
        Expect(list[0]);
        list = [];
        Expect(Routee.NoRoutee);
        var occupied = new ActorRefRoutee(new Ref(AddressFor(1), "occupied"));
        var available = new ActorRefRoutee(actor);
        var differing = new ClusterMetricsChanged(ImmutableHashSet.Create(Cpu(address, 0), Cpu(AddressFor(1), 1)));
        current.MetricsChanged(differing);
        candidate.MetricsChanged(differing);
        list = [available, occupied];
        Expect(available);
        (list[0], list[1]) = (list[1], list[0]);
        Expect(available);
        var selector = new ExternalSelector(address);
        var custom = new CandidateAdaptiveLogic(system, selector);
        list = [available];
        if (!ReferenceEquals(custom.Select("", list), available)) throw new InvalidOperationException("Custom selection failed.");
        selector.Weight = 0;
        if (!ReferenceEquals(custom.Select("", list), Routee.NoRoutee)) throw new InvalidOperationException("Custom weights were cached.");
    }

    private Routee[] Next()
    {
        if (!ReplaceEachCall) return _first;
        _alternate = !_alternate;
        return _alternate ? _second : _first;
    }

    [Benchmark(Baseline = true)] public Routee Current() => _baseline.Select("", Next());
    [Benchmark] public Routee Candidate() => _candidate.Select("", Next());
    [GlobalCleanup] public Task Stop() => _system?.Terminate() ?? Task.CompletedTask;
}
