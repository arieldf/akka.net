//-----------------------------------------------------------------------
// <copyright file="AckedReceiveBufferBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using Akka.Remote;
using BenchmarkDotNet.Attributes;

namespace Akka.Benchmarks.Remoting;

[MemoryDiagnoser]
public class AckedReceiveBufferBenchmarks
{
    private sealed record Message(SeqNo Seq) : IHasSequenceNumber;
    private AckedReceiveBuffer<Message> _buffer = new();

    [Params(0, 8, 128)]
    public int Gaps { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _buffer = new AckedReceiveBuffer<Message>().Receive(new Message(0));
        for (var i = 1; i <= Gaps; i++)
            _buffer = _buffer.Receive(new Message(2 * i));
    }

    [Benchmark]
    public object ExtractDeliverable() => _buffer.ExtractDeliverable();
}
