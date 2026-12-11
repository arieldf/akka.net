//-----------------------------------------------------------------------
// <copyright file="SourceCycleMaterializationSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Akka.Streams.Dsl;
using Akka.Streams.TestKit;
using Akka.TestKit;
using Xunit;

namespace Akka.Streams.Tests.Dsl;

public sealed class SourceCycleMaterializationSpec : AkkaSpec
{
    public SourceCycleMaterializationSpec(ITestOutputHelper output) : base(output)
    {
    }

    [Fact(DisplayName = "Source.Cycle starts at the beginning each time a source is materialized")]
    public async Task Should_StartAtFirstElement_When_RematerializedAfterTake()
    {
        var cycle = Source.Cycle(() => Enumerable.Range(1, 10).GetEnumerator()).Take(2);
        for (var i = 0; i < 3; i++)
        {
            var values = await cycle.RunWith(Sink.Seq<int>(), Sys.Materializer())
                .WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(new[] { 1, 2 }, values);
        }
    }

    [Fact(DisplayName = "Concurrent Source.Cycle subscribers advance independently through each repetition")]
    public async Task Should_KeepIndependentPositions_When_SubscribersInterleaveDemand()
    {
        var cycle = Source.Cycle(() => Enumerable.Range(1, 3).GetEnumerator()).Take(4);
        var first = cycle.RunWith(this.SinkProbe<int>(), Sys.Materializer());
        var second = cycle.RunWith(this.SinkProbe<int>(), Sys.Materializer());
        var timeout = TimeSpan.FromSeconds(3);

        foreach (var expected in new[] { 1, 2, 3, 1 })
        {
            await first.RequestAsync(1);
            Assert.Equal(expected, await first.ExpectNextAsync(timeout));
            await second.RequestAsync(1);
            Assert.Equal(expected, await second.ExpectNextAsync(timeout));
        }

        await first.ExpectCompleteAsync().WaitAsync(timeout);
        await second.ExpectCompleteAsync().WaitAsync(timeout);
    }
}
