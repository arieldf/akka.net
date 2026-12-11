//-----------------------------------------------------------------------
// <copyright file="FlowScanAsyncCompletionSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Threading.Tasks;
using Akka.Streams.Dsl;
using Akka.TestKit;
using Xunit;
using Directive = Akka.Streams.Supervision.Directive;

namespace Akka.Streams.Tests.Dsl;

public sealed class FlowScanAsyncCompletionSpec : AkkaSpec
{
    public FlowScanAsyncCompletionSpec(ITestOutputHelper output) : base(output)
    {
    }

    [Theory(DisplayName = "ScanAsync completes after supervision skips the final element")]
    [InlineData(Directive.Resume, true)]
    [InlineData(Directive.Restart, true)]
    [InlineData(Directive.Resume, false)]
    [InlineData(Directive.Restart, false)]
    public async Task Should_CompleteWithSeed_When_FinalElementIsSkipped(Directive directive, bool faultedTask)
    {
        var values = await Source.Single(1)
            .ScanAsync(0, (_, _) => faultedTask
                ? Task.FromException<int>(new InvalidOperationException())
                : throw new InvalidOperationException())
            .WithAttributes(ActorAttributes.CreateSupervisionStrategy(_ => directive))
            .RunWith(Sink.Seq<int>(), Sys.Materializer())
            .WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(new[] { 0 }, values);
    }

    [Fact(DisplayName = "ScanAsync waits for the outstanding final result before completing")]
    public async Task Should_EmitFinalResult_When_UpstreamCompletesWhileScanning()
    {
        var timeout = TimeSpan.FromSeconds(3);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var result = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var values = Source.Single(1)
            .ScanAsync(0, (_, _) =>
            {
                started.TrySetResult();
                return result.Task;
            })
            .RunWith(Sink.Seq<int>(), Sys.Materializer());

        await started.Task.WaitAsync(timeout);
        result.SetResult(1);
        Assert.Equal(new[] { 0, 1 }, await values.WaitAsync(timeout));
    }
}
