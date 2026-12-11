//-----------------------------------------------------------------------
// <copyright file="FlowGroupedBufferSpec.cs" company="Akka.NET Project">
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
using Akka.TestKit;
using Xunit;

namespace Akka.Streams.Tests.Dsl;

public sealed class FlowGroupedBufferSpec : AkkaSpec
{
    public FlowGroupedBufferSpec(ITestOutputHelper output) : base(output)
    {
    }

    [Theory(DisplayName = "Grouped emits independent batches and completes without an extra empty group")]
    [InlineData(0, 3)]
    [InlineData(4, 1)]
    [InlineData(6, 3)]
    [InlineData(7, 3)]
    public async Task Should_KeepEachGroupIntact_When_UpstreamCompletes(int count, int size)
    {
        var elements = Enumerable.Range(1, count).ToArray();
        var groups = await Source.From(elements).Grouped(size)
            .RunWith(Sink.Seq<IEnumerable<int>>(), Sys.Materializer())
            .WaitAsync(TimeSpan.FromSeconds(3));

        var expected = elements.Chunk(size).ToArray();
        Assert.Equal(expected.Length, groups.Count);
        for (var i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], groups[i]);
    }
}
