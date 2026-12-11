//-----------------------------------------------------------------------
// <copyright file="ConsistentHashingRoutingLogicSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System.Threading.Tasks;
using Akka.Routing;
using Akka.TestKit;
using Xunit;

namespace Akka.Tests.Routing;

public sealed class ConsistentHashingRoutingLogicSpec : AkkaSpec
{
    public ConsistentHashingRoutingLogicSpec(ITestOutputHelper output) : base(output)
    {
    }

    [Fact(DisplayName = "Consistent hashing should detect edits to an equivalent replacement array")]
    public void Should_RebuildRing_When_EquivalentReplacementIsEdited()
    {
        var logic = new ConsistentHashingRoutingLogic(Sys, 10, key => key);
        var original = new ActorRefRoutee(TestActor);
        var routees = new Routee[] { original };
        var replacement = new Routee[] { new ActorRefRoutee(TestActor) };

        Assert.Same(original, logic.Select("key", routees));
        Assert.Same(original, logic.Select("key", routees));
        Assert.Same(original, logic.Select("key", replacement));

        var updated = new ActorRefRoutee(Sys.DeadLetters);
        replacement[0] = updated;
        Assert.Same(updated, logic.Select("key", replacement));
        Assert.Same(original, logic.Select("key", routees));
    }

    [Fact(DisplayName = "Concurrent consistent hash selections should use their own routee sets")]
    public void Should_SelectFromRequestedRoutees_When_RingsAreReplacedConcurrently()
    {
        var logic = new ConsistentHashingRoutingLogic(Sys, 10, key => key);
        var first = new Routee[] { new ActorRefRoutee(TestActor) };
        var second = new Routee[] { new ActorRefRoutee(Sys.DeadLetters) };

        Parallel.For(0, 128, i =>
        {
            var routees = (i & 1) == 0 ? first : second;
            Assert.Same(routees[0], logic.Select("key", routees));
        });
    }
}
