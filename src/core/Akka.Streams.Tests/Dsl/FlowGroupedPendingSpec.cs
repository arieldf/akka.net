//-----------------------------------------------------------------------
// <copyright file="FlowGroupedPendingSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Akka.Streams.Dsl;
using Akka.Streams.TestKit;
using Akka.TestKit;
using Xunit;

namespace Akka.Streams.Tests.Dsl;

public sealed class FlowGroupedPendingSpec : AkkaSpec
{
    public FlowGroupedPendingSpec(ITestOutputHelper output) : base(output)
    {
    }

    [Fact(DisplayName = "GroupedWeightedWithin preserves zero as a pending element between groups and at completion")]
    public async Task Should_RetainZero_When_ItStartsANewGroup()
    {
        var input = new[] { 1, 0, 2, 0 };
        var groups = await Source.From(input)
            .GroupedWeightedWithin(3, TimeSpan.FromSeconds(30), _ => 2)
            .RunWith(Sink.Seq<IEnumerable<int>>(), Sys.Materializer())
            .WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(input, groups.Select(group => group.Single()));
    }

    [Fact(DisplayName = "GroupedWeightedWithin retains a trailing false until downstream requests its group")]
    public async Task Should_EmitPendingFalse_When_DemandIsDelayed()
    {
        var timeout = TimeSpan.FromSeconds(3);
        var costed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var probe = Source.From(new[] { true, false })
            .GroupedWeightedWithin(3, TimeSpan.FromSeconds(30), value =>
            {
                if (!value)
                    costed.TrySetResult();
                return 2;
            })
            .RunWith(this.SinkProbe<IEnumerable<bool>>(), Sys.Materializer());

        await costed.Task.WaitAsync(timeout);
        await probe.RequestAsync(1);
        Assert.True(Assert.Single(await probe.ExpectNextAsync(timeout)));
        await probe.RequestAsync(1);
        Assert.False(Assert.Single(await probe.ExpectNextAsync(timeout)));
        await probe.ExpectCompleteAsync().WaitAsync(timeout);
    }
}
