#nullable enable

using System.Buffers;
using System.Text;
using Akka.Configuration;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Microsoft.Extensions.Configuration;
using Perfolizer.Horology;

var config = DefaultConfig.Instance.AddExporter(JsonExporter.Full).AddJob(Job.Default
    .WithToolchain(InProcessEmitToolchain.Instance).WithWarmupCount(3).WithIterationCount(7)
    .WithIterationTime(TimeInterval.FromMilliseconds(150)));
var run = BenchmarkSwitcher.FromAssembly(typeof(ConfigConversion).Assembly).Run(args, config);
Environment.ExitCode = run.SelectMany(s => s.Reports).All(r => r.Success) ? 0 : 1;

[MemoryDiagnoser]
public class ConfigConversion
{
    [Params(5, 150)]
    public int Sections { get; set; }
    private IConfiguration _root = null!;

    [GlobalSetup]
    public void Setup()
    {
        var values = new Dictionary<string, string?>();
        for (var i = 0; i < Sections; i++)
        {
            var path = $"hosts:service_{i}";
            values[$"{path}:enabled"] = "True";
            values[$"{path}:role"] = "worker";
            values[$"{path}:ports:0"] = "123";
            values[$"{path}:ports:1"] = "456";
            values[$"{path}:config.with.dots"] = "example";
        }
        // Non-contiguous numeric keys and a section with both a scalar and named children.
        values["ordered:10"] = "ten";
        values["ordered:2"] = "two";
        values["mixed"] = "scalar";
        values["mixed:child"] = "child";
        _root = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        if (Current().ToString() != SnapshotChildren().ToString())
            throw new InvalidOperationException("Configuration shape changed");
    }

    [Benchmark(Baseline = true)]
    public Config Current() => Akka.Hosting.Configuration.ConfigurationHoconAdapter.ToHocon(_root);

    [Benchmark]
    public Config SnapshotChildren() => Review.Hosting.ConfigurationHoconAdapter.ToHocon(_root);
}

[MemoryDiagnoser]
public class JsonFrame
{
    [Params("string", "numbers")]
    public string Data { get; set; } = "";
    private ReadOnlySequence<byte> _bytes;

    [GlobalSetup]
    public void Setup()
    {
        var field = Data == "string"
            ? System.Text.Json.JsonSerializer.Serialize(new string('a', 4096) + " space } {")
            : "[" + string.Join(", ", Enumerable.Range(0, 850)) + "]";
        var json = "{ \"x\": " + field + " }";
        _bytes = new ReadOnlySequence<byte>(Encoding.UTF8.GetBytes(json));
        var baseline = Current();
        var candidate = CheckWhitespaceOutsideStrings();
        if (!baseline.ToArray().SequenceEqual(_bytes.ToArray()) || !candidate.ToArray().SequenceEqual(_bytes.ToArray()))
            throw new InvalidOperationException("Framed bytes differ");
    }

    [Benchmark(Baseline = true)]
    public ReadOnlySequence<byte> Current()
    {
        var parser = new Akka.Streams.Implementation.JsonObjectParser();
        parser.Offer(_bytes);
        return parser.Poll().Value;
    }

    [Benchmark]
    public ReadOnlySequence<byte> CheckWhitespaceOutsideStrings()
    {
        var parser = new Review.Streams.JsonObjectParser();
        parser.Offer(_bytes);
        return parser.Poll().Value;
    }
}
