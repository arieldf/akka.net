#nullable enable
using System.Buffers;
using System.Collections.Immutable;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Perfolizer.Horology;
using Akka.Actor;
using Akka.Cluster;
using Akka.Configuration;
using Akka.Routing;
using Akka.Remote;
using Akka.Util;
using Google.Protobuf;
using Payload = Akka.Remote.Serialization.Proto.Msg.Payload;

var config = ManualConfig.Create(DefaultConfig.Instance)
    .AddJob(Job.Default.WithToolchain(InProcessEmitToolchain.Instance)
        .WithWarmupCount(3).WithIterationCount(7).WithIterationTime(TimeInterval.FromMilliseconds(100)));
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);

[MemoryDiagnoser]
public class Recovery
{
    [Params(100, 1000, 5000)]
    public int Count { get; set; }
    private IImmutableSet<string> _entities = null!;
    private const int Batch = 5;
    [GlobalSetup]
    public void Setup()
    {
        _entities = Enumerable.Range(1, Count).Select(i => $"e{i}").ToImmutableHashSet();
        var remaining = _entities;
        var delivered = new HashSet<string>();
        while (remaining.Count > 0)
        {
            var (batch, rest) = CandidateBatch(remaining);
            if (batch.Count != Math.Min(Batch, remaining.Count) || batch.Any(id => !delivered.Add(id)))
                throw new InvalidOperationException("Batch has the wrong size or contains repeated IDs.");
            remaining = rest;
        }
        if (!delivered.SetEquals(_entities) || Current() != Count)
            throw new InvalidOperationException("The recovery partition missed IDs.");
    }

    private static (IImmutableSet<string>, IImmutableSet<string>) CurrentBatch(IImmutableSet<string> pending)
    {
        var ids = pending.ToList();
        return (ids.Take(Batch).ToImmutableHashSet(), ids.Skip(Batch).ToImmutableHashSet());
    }
    private static (IImmutableSet<string>, IImmutableSet<string>) CandidateBatch(IImmutableSet<string> pending)
    {
        var batch = pending.Take(Batch).ToImmutableHashSet();
        return (batch, pending.Except(batch));
    }
    [Benchmark(Baseline = true)]
    public int Current()
    {
        var sent = 0;
        var pending = _entities;
        while (pending.Count > 0)
        {
            var (batch, rest) = CurrentBatch(pending);
            pending = rest;
            sent += batch.Count;
        }
        return sent;
    }
    [Benchmark]
    public int Candidate()
    {
        var sent = 0;
        var pending = _entities;
        while (pending.Count > 0)
        {
            var (batch, rest) = CandidateBatch(pending);
            pending = rest;
            sent += batch.Count;
        }
        return sent;
    }
}

[MemoryDiagnoser]
public class Placement
{
    [Params(4, 16, 64)] public int Nodes { get; set; }
    private sealed class Ref(Address address) : MinimalActorRef
    {
        public override ActorPath Path { get; } = new RootActorPath(address) / "test";
        public override IActorRefProvider Provider => throw new NotSupportedException();
    }
    private ImmutableSortedSet<Address> _nodes = null!;
    private IEnumerable<Routee> _routees = null!;
    private Address _self = null!;
    [GlobalSetup]
    public void Setup()
    {
        var nodes = Enumerable.Range(0, Nodes).Select(i => new Address("akka.tcp", "system", "127.0.0.1", 3000 + i)).ToArray();
        _self = nodes[0];
        _nodes = nodes.ToImmutableSortedSet(Member.AddressOrdering);
        _routees = Enumerable.Range(0, Nodes * 8 - 1).Select(i =>
            (Routee)new ActorRefRoutee(new Ref(nodes[i % Nodes]))).ToArray();
        if (Current() != nodes[^1] || Current() != Candidate()) throw new InvalidOperationException();
    }
    private Address FullAddress(Routee routee)
    {
        var address = routee switch { ActorRefRoutee r => r.Actor.Path.Address, ActorSelectionRoutee r => r.Selection.Anchor.Path.Address, _ => null };
        return string.IsNullOrEmpty(address?.Host) || !address.Port.HasValue ? _self : address;
    }
    [Benchmark(Baseline = true)]
    public Address? Current()
    {
        var routees = _routees.ToList();
        if (_nodes.IsEmpty || routees.Count >= Nodes * 8) return null;
        var counts = _nodes.ToDictionary(x => x, n => routees.Count(r => n == FullAddress(r)));
        var target = counts.Aggregate((min, x) => x.Value < min.Value ? x : min);
        return target.Value < 8 ? target.Key : null;
    }
    [Benchmark]
    public Address? Candidate()
    {
        if (_nodes.IsEmpty || _routees.Count() >= Nodes * 8) return null;
        var counts = _nodes.ToDictionary(x => x, _ => 0);
        foreach (var routee in _routees)
        {
            var address = FullAddress(routee);
            if (counts.TryGetValue(address, out var count)) counts[address] = count + 1;
        }
        var target = counts.Aggregate((min, x) => x.Value < min.Value ? x : min);
        return target.Value < 8 ? target.Key : null;
    }
}

[MemoryDiagnoser]
public class MemberDiff
{
    [Params(8,128)] public int Nodes { get; set; }
    private MembershipState _old = null!;
    private MembershipState _next = null!;
    [GlobalSetup]
    public void Setup()
    {
        var members = Enumerable.Range(0, Nodes).Select(i => Member.Create(
            new UniqueAddress(new Address("akka.tcp", "system", "127.0.0.1", 3000 + i), i+1),
            i, MemberStatus.Up, ImmutableHashSet<string>.Empty, AppVersion.Zero)).ToImmutableSortedSet();
        var self = members.First().UniqueAddress;
        var gossip = new Gossip(members);
        _old = new MembershipState(gossip, self);
        _next = new MembershipState(gossip.Seen(self), self);
        if (ReferenceEquals(_old, _next) || !ReferenceEquals(_old.Members, _next.Members)
            || Current().Count != 0 || Candidate().Count != 0) throw new InvalidOperationException();
    }
    [Benchmark(Baseline = true)]
    public ImmutableList<ClusterEvent.IMemberEvent> Current() => ClusterEvent.DiffMemberEvents(_old, _next);
    [Benchmark]
    public ImmutableList<ClusterEvent.IMemberEvent> Candidate() => ReferenceEquals(_old.Members, _next.Members)
        ? ImmutableList<ClusterEvent.IMemberEvent>.Empty : ClusterEvent.DiffMemberEvents(_old, _next);
}

[MemoryDiagnoser]
public class ClassicPayload
{
    [Params(16, 1024, 65536)] public int Bytes { get; set; }
    private ExtendedActorSystem _system = null!;
    private Payload _payload = null!;
    [GlobalSetup]
    public void Setup()
    {
        var config = ConfigurationFactory.ParseString("""
          akka.loglevel = WARNING
          akka.actor.serializers.primitive = "Akka.Remote.Serialization.PrimitiveSerializers, Akka.Remote"
          akka.actor.serialization-settings.primitive.use-legacy-behavior = on
          """);
        _system = (ExtendedActorSystem)ActorSystem.Create("payload-bench", config);
        var data = new string('a', Bytes);
        _payload = new Payload { SerializerId = 17, MessageManifest = ByteString.CopyFromUtf8("System.String, System.Private.CoreLib"), Message = ByteString.CopyFromUtf8(data) };
        if (!Equals(data, Current()) || !Equals(data, Candidate())) throw new InvalidOperationException();
    }
    [GlobalCleanup] public Task Cleanup() => _system.Terminate();
    [Benchmark(Baseline = true)]
    public object Current() => MessageSerializer.Deserialize(_system, _payload);
    [Benchmark]
    public object Candidate()
    {
        if (_system.Serialization.TryGetSerializerById(_payload.SerializerId) is not Akka.Remote.Serialization.PrimitiveSerializers)
            return MessageSerializer.Deserialize(_system, _payload);

        return _system.Serialization.Deserialize(new ReadOnlySequence<byte>(_payload.Message.Memory),
            _payload.SerializerId, new ReadOnlySequence<byte>(_payload.MessageManifest.Memory));
    }
}
