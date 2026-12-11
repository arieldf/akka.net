#nullable enable
using System.Collections.Immutable;
using System.Threading.Channels;
using Akka.Actor;
using Akka.Configuration;
using Akka.Delivery;
using Akka.Routing;
using Akka.Util;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Perfolizer.Horology;

var config = DefaultConfig.Instance
    .AddExporter(JsonExporter.Full)
    .AddJob(Job.Default.WithToolchain(InProcessEmitToolchain.Instance)
        .WithLaunchCount(1).WithWarmupCount(4).WithIterationCount(8)
        .WithIterationTime(TimeInterval.FromMilliseconds(120)));
var summaries = BenchmarkSwitcher.FromAssembly(typeof(ChunkDrain).Assembly).Run(args, config).ToArray();
Environment.ExitCode = summaries.Length > 0 && summaries.SelectMany(s => s.Reports).All(r => r.Success) ? 0 : 1;

[MemoryDiagnoser]
public class ChunkDrain
{
    [Params(1, 32, 256)]
    public int Count { get; set; }
    private ImmutableList<ConsumerController.SequencedMessage<int>> _chunks = null!;

    [GlobalSetup]
    public void Setup()
    {
        _chunks = Enumerable.Range(0, Count).Select(i =>
            new ConsumerController.SequencedMessage<int>("producer", i, i, i == 0, false)).ToImmutableList();
        if (DrainInOrder() != Count)
            throw new InvalidOperationException("Missing chunk");
    }

    [Benchmark]
    public int DrainInOrder()
    {
        var list = _chunks;
        var expected = 0;
        while (!list.IsEmpty)
        {
            if (list.First().SeqNr != expected++)
                throw new InvalidOperationException("Chunk order changed");
#if CANDIDATE
            list = list.RemoveAt(0);
#else
            list = list.Skip(1).ToImmutableList();
#endif
        }
        return expected;
    }
}

[MemoryDiagnoser]
public class ConfigLookup
{
    private Config _config = null!;

    [GlobalSetup]
    public void Setup()
    {
        _config = ConfigurationFactory.ParseString("akka.actor.some-setting = default-dispatcher");
        if (ReadSetting() != "default-dispatcher")
            throw new InvalidOperationException("Wrong config value");
    }

    [Benchmark]
    public string ReadSetting() => _config.GetString("akka.actor.some-setting");
}

[MemoryDiagnoser]
public class StableRouting
{
    [Params(4, 64, 512)]
    public int Count { get; set; }
    private ConsistentHashingRoutingLogic _logic = null!;
    private Routee[] _routees = null!;
    private string[] _keys = null!;
    private ActorSystem _system = null!;
    private int _index;

    [GlobalSetup]
    public void Setup()
    {
        _system = Systems.Create();
        _logic = new ConsistentHashingRoutingLogic(_system, 10, o => o);
        _routees = Enumerable.Range(0, Count).Select(i => (Routee)new NamedRoutee(i)).ToArray();
        _keys = Enumerable.Range(0, 128).Select(i => $"key-{i}").ToArray();
        var mapping = _keys.Select(key => _logic.Select(key, _routees)).ToArray();
        if (mapping.Distinct().Count() == 1 || !mapping.SequenceEqual(_keys.Select(key => _logic.Select(key, _routees))))
            throw new InvalidOperationException("Inconsistent routing");
    }

    [Benchmark]
    public Routee Select() => _logic.Select(_keys[_index++ & 127], _routees);

    [GlobalCleanup]
    public Task Cleanup() => _system.Terminate();

    private sealed class NamedRoutee(int id) : Routee
    {
        public override string ToString() => $"routee-{id}";
    }
}

[MemoryDiagnoser]
public class WildcardDelivery
{
    private const int BatchSize = 128;
    [Params(1, 16, 128)]
    public int Count { get; set; }
    private ActorSelection _selection = null!;
    private ActorSystem _system = null!;

    [GlobalSetup]
    public async Task Setup()
    {
        _system = Systems.Create();
        var parent = _system.ActorOf(Props.Create(() => new Parent(Count)));
        await parent.Ask<bool>("ready", TimeSpan.FromSeconds(15));
        _selection = new ActorSelection(parent, "target-*");
    }

    [Benchmark(OperationsPerInvoke = BatchSize)]
    public async Task SendAndReceive()
    {
        var batch = new Batch(BatchSize);
        for (var i = 0; i < BatchSize; i++)
            _selection.Tell(batch, ActorRefs.NoSender);
        await batch.Completed.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }

    [GlobalCleanup]
    public Task Cleanup() => _system.Terminate();

    public sealed class Parent : ReceiveActor
    {
        public Parent(int count)
        {
            for (var i = 0; i < count; i++)
                Context.ActorOf(Props.Create<Receiver>(), i == 0 ? "target-000" : $"worker-{i:000}");
            Receive<string>(_ => Sender.Tell(true));
        }
    }

    public sealed class Receiver : ReceiveActor
    {
        public Receiver() => Receive<Batch>(batch => batch.Received());
    }

    public sealed class Batch(int remaining)
    {
        public TaskCompletionSource Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Received()
        {
            if (Interlocked.Decrement(ref remaining) == 0)
                Completed.SetResult();
        }
    }
}

internal static class Systems
{
    public static ActorSystem Create() => ActorSystem.Create("PerfTest", ConfigurationFactory.ParseString(
        "akka.stdout-loglevel = OFF\nakka.loglevel = OFF\nakka.log-dead-letters = 0"));
}

[MemoryDiagnoser]
public class ChunkDelivery
{
    [Params(1, 32, 256)]
    public int Count { get; set; }
    private ActorSystem _system = null!;
    private byte[] _payload = null!;
    private readonly Channel<IActorRef> _requests = Channel.CreateUnbounded<IActorRef>();
    private readonly Channel<byte[]> _received = Channel.CreateUnbounded<byte[]>();
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [GlobalSetup]
    public async Task Setup()
    {
        _system = ActorSystem.Create("Delivery", ConfigurationFactory.ParseString("""
            akka.reliable-delivery.producer-controller.chunk-large-messages = 1024b
            akka.loglevel = OFF
            akka.stdout-loglevel = OFF
            """));
        _payload = new byte[Count * 1024];
        new Random(47).NextBytes(_payload);
        var producer = _system.ActorOf(ProducerController.Create<byte[]>(_system, "p", Option<Props>.None));
        var consumer = _system.ActorOf(ConsumerController.Create<byte[]>(_system, Option<IActorRef>.None));
        var endpoints = _system.ActorOf(Props.Create(() => new Endpoints(_requests, _received)));
        producer.Tell(new ProducerController.Start<byte[]>(endpoints));
        consumer.Tell(new ConsumerController.Start<byte[]>(endpoints));
        consumer.Tell(new ConsumerController.RegisterToProducerController<byte[]>(producer));
        await Deliver();
    }

    [Benchmark]
    public async Task Deliver()
    {
        var sendTo = await _requests.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
        sendTo.Tell(_payload);
        var result = await _received.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
        if (!result.AsSpan().SequenceEqual(_payload))
            throw new InvalidOperationException("Wrong payload");
    }

    [GlobalCleanup]
    public Task Cleanup() => _system.Terminate();

    public sealed class Endpoints : ReceiveActor
    {
        public Endpoints(Channel<IActorRef> requests, Channel<byte[]> received)
        {
            Receive<ProducerController.RequestNext<byte[]>>(r => requests.Writer.TryWrite(r.SendNextTo));
            Receive<ConsumerController.Delivery<byte[]>>(delivery =>
            {
                delivery.ConfirmTo.Tell(ConsumerController.Confirmed.Instance);
                received.Writer.TryWrite(delivery.Message);
            });
        }
    }
}
