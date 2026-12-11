//-----------------------------------------------------------------------
// <copyright file="FlowSelectManyDisposalSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Akka.Streams.Dsl;
using Akka.TestKit;
using Xunit;
using Directive = Akka.Streams.Supervision.Directive;

namespace Akka.Streams.Tests.Dsl;

public sealed class FlowSelectManyDisposalSpec : AkkaSpec
{
    public FlowSelectManyDisposalSpec(ITestOutputHelper output) : base(output)
    {
    }

    [Fact(DisplayName = "SelectMany runs iterator cleanup when downstream cancels early")]
    public async Task Should_ExecuteIteratorFinally_When_DownstreamTakesOne()
    {
        var disposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IEnumerable<int> Three(int value)
        {
            try
            {
                yield return value;
                yield return value + 1;
                yield return value + 2;
            }
            finally
            {
                disposed.TrySetResult();
            }
        }

        var timeout = TimeSpan.FromSeconds(3);
        var values = await Source.Single(1).SelectMany(Three).Take(1)
            .RunWith(Sink.Seq<int>(), Sys.Materializer()).WaitAsync(timeout);

        Assert.Equal(new[] { 1 }, values);
        await disposed.Task.WaitAsync(timeout);
    }

    [Theory(DisplayName = "SelectMany disposes each exhausted or supervised iterator exactly once")]
    [InlineData(0, Directive.Stop)]
    [InlineData(1, Directive.Stop)]
    [InlineData(-1, Directive.Resume)]
    [InlineData(-1, Directive.Restart)]
    public async Task Should_DisposeBeforeReplacingIterator_When_AdvancingToNextInput(int length, Directive directive)
    {
        var first = new TrackingIterator(length);
        var second = new TrackingIterator(1);
        var disposedBeforeReplacement = false;

        var values = await Source.From(new[] { 1, 2 })
            .SelectMany(value =>
            {
                if (value == 1)
                    return first;
                disposedBeforeReplacement = first.Disposals == 1;
                return second;
            })
            .WithAttributes(ActorAttributes.CreateSupervisionStrategy(_ => directive))
            .RunWith(Sink.Seq<int>(), Sys.Materializer()).WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(length == 1 ? new[] { 1, 1 } : new[] { 1 }, values);
        Assert.True(disposedBeforeReplacement);
        Assert.Equal(1, first.Disposals);
        Assert.Equal(1, second.Disposals);
    }

    [Fact(DisplayName = "Source.Cycle releases exhausted and partially consumed enumerators")]
    public async Task Should_ReleaseEachCycle_When_CancelledMidRepetition()
    {
        var timeout = TimeSpan.FromSeconds(3);
        var iterators = new Queue<TrackingIterator>();
        var cycle = Source.Cycle(() => iterators.Dequeue()).Take(3);

        for (var run = 0; run < 2; run++)
        {
            var first = new TrackingIterator(2);
            var second = new TrackingIterator(2);
            iterators.Enqueue(first);
            iterators.Enqueue(second);

            var values = await cycle.RunWith(Sink.Seq<int>(), Sys.Materializer()).WaitAsync(timeout);

            Assert.Equal(new[] { 1, 2, 1 }, values);
            await second.Disposed.Task.WaitAsync(timeout);
            Assert.Equal(1, first.Disposals);
            Assert.Equal(1, second.Disposals);
        }
    }

    [Fact(DisplayName = "SelectMany disposes a failed iterator when stopping supervision terminates the stage")]
    public async Task Should_DisposeOnce_When_IterationFails()
    {
        var iterator = new TrackingIterator(-1);
        var timeout = TimeSpan.FromSeconds(3);
        var result = Source.Single(1).SelectMany(_ => iterator)
            .RunWith(Sink.Seq<int>(), Sys.Materializer());

        await Assert.ThrowsAsync<AggregateException>(() => result.WaitAsync(timeout));
        await iterator.Disposed.Task.WaitAsync(timeout);
        Assert.Equal(1, iterator.Disposals);
    }

    private sealed class TrackingIterator(int length) : IEnumerator<int>, IEnumerable<int>
    {
        public int Disposals { get; private set; }
        public TaskCompletionSource Disposed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Current { get; private set; }
        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (length < 0)
                throw new InvalidOperationException();
            return ++Current <= length;
        }

        public void Dispose()
        {
            Disposals++;
            Disposed.TrySetResult();
        }

        public IEnumerator<int> GetEnumerator() => this;
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public void Reset() => throw new NotSupportedException();
    }
}
