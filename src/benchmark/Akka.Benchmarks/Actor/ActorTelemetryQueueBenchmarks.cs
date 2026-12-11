//-----------------------------------------------------------------------
// <copyright file="ActorTelemetryQueueBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Akka.Actor;
using BenchmarkDotNet.Attributes;

namespace Akka.Benchmarks.Actor;

/// <summary>
/// Compares delivery storage in the FIFO used by UnboundedMessageQueue. Each operation
/// enqueues and dequeues one message in a single-threaded burst. Precompute the inputs
/// to isolate queue and allocation costs from clocks, activity creation and dispatch.
/// </summary>
[MemoryDiagnoser]
public class ActorTelemetryQueueBenchmarks
{
    private readonly record struct InlineEntry(Envelope Envelope, long Timestamp, ActivityContext Parent);
    private readonly record struct CompactEntry(Envelope Envelope, long Timestamp, ParentContext? Parent);
    private sealed record ParentContext(ActivityContext Context);

    private const int BatchSize = 1000;
    private readonly Envelope _envelope = new(new object(), ActorRefs.Nobody);
    private readonly ActivityContext?[] _parents = new ActivityContext?[BatchSize];
    private readonly ConcurrentQueue<Envelope> _baseline = new();
    private readonly ConcurrentQueue<InlineEntry> _inline = new();
    private readonly ConcurrentQueue<CompactEntry> _compact = new();

    [Params(0, 1, 100)]
    public int ParentPercent { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        for (var i = 0; i < BatchSize; i++)
        {
            if (i % 100 < ParentPercent)
                _parents[i] = new ActivityContext(ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(),
                    ActivityTraceFlags.Recorded);
        }

        // All deliveries reuse one message instance. Verify each queue preserves the parent
        // and the synthetic timestamp of each individual send, including absent parents.
        FillInline();
        FillCompact();
        for (var i = 0; i < BatchSize; i++)
        {
            if (!_inline.TryDequeue(out var inline) || !_compact.TryDequeue(out var compact)
                || !ReferenceEquals(inline.Envelope.Message, _envelope.Message)
                || !ReferenceEquals(compact.Envelope.Message, _envelope.Message)
                || inline.Timestamp != i || compact.Timestamp != i
                || inline.Parent != _parents[i].GetValueOrDefault() || compact.Parent?.Context != _parents[i])
                throw new InvalidOperationException($"Delivery metadata mismatch at index {i}.");
        }

        // The memory diagnoser measures allocations, not the space taken by reusable slots.
        Console.WriteLine($"Value sizes in bytes (excluding queue overhead and referenced objects): " +
            $"Envelope={Unsafe.SizeOf<Envelope>()}, inline={Unsafe.SizeOf<InlineEntry>()}, " +
            $"compact={Unsafe.SizeOf<CompactEntry>()}");
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = BatchSize)]
    public int EnvelopeOnly()
    {
        for (var i = 0; i < BatchSize; i++)
            _baseline.Enqueue(_envelope);

        var count = 0;
        while (_baseline.TryDequeue(out var envelope))
            count += ReferenceEquals(envelope.Message, _envelope.Message) ? 1 : 0;
        return count;
    }

    private void FillInline()
    {
        for (var i = 0; i < BatchSize; i++)
            _inline.Enqueue(new InlineEntry(_envelope, i, _parents[i].GetValueOrDefault()));
    }

    [Benchmark(OperationsPerInvoke = BatchSize)]
    public long InlineContext()
    {
        FillInline();
        long checksum = 0;
        while (_inline.TryDequeue(out var entry))
        {
            checksum += ReferenceEquals(entry.Envelope.Message, _envelope.Message) ? 1 : 0;
            checksum += entry.Timestamp + (int)entry.Parent.TraceFlags;
        }
        return checksum;
    }

    private void FillCompact()
    {
        for (var i = 0; i < BatchSize; i++)
            _compact.Enqueue(new CompactEntry(_envelope, i,
                _parents[i] is { } parent ? new ParentContext(parent) : null));
    }

    [Benchmark(OperationsPerInvoke = BatchSize)]
    public long OptionalContextReference()
    {
        FillCompact();
        long checksum = 0;
        while (_compact.TryDequeue(out var entry))
        {
            checksum += ReferenceEquals(entry.Envelope.Message, _envelope.Message) ? 1 : 0;
            checksum += entry.Timestamp + (int)(entry.Parent?.Context.TraceFlags ?? ActivityTraceFlags.None);
        }
        return checksum;
    }
}
