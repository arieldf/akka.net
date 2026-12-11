//-----------------------------------------------------------------------
// <copyright file="DurableProducerQueueBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using BenchmarkDotNet.Attributes;
using static Akka.Delivery.DurableProducerQueue;

namespace Akka.Benchmarks.Persistence;

[MemoryDiagnoser]
public class DurableProducerQueueBenchmarks
{
    [Params(8, 50, 512)]
    public int Count { get; set; }
    private State<string> _initial;

    [GlobalSetup]
    public void Setup()
    {
        _initial = State<string>.Empty;
        for (var i = 1; i <= Count; i++)
            _initial = _initial.AddMessageSent(new MessageSent<string>(i, "m", true, NoQualifier, i));
    }

    [Benchmark(Baseline = true)]
    public State<string> Filter()
    {
        var state = _initial;
        for (var i = 1; i <= Count; i++)
            state = state.AddConfirmed(i, NoQualifier, i);
        return state;
    }

    [Benchmark]
    public State<string> ConfirmInOrder()
    {
        var state = _initial;
        for (var i = 1; i <= Count; i++)
            state = state.AddConfirmedInOrder(i, NoQualifier, i);
        return state;
    }
}
