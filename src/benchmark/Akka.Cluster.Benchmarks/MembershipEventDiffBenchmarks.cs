//-----------------------------------------------------------------------
// <copyright file="MembershipEventDiffBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using Akka.Actor;
using Akka.Benchmarks.Configurations;
using Akka.Cluster.Tests;
using BenchmarkDotNet.Attributes;

namespace Akka.Cluster.Benchmarks;

/// <summary>Measures membership event computation for gossip updates.</summary>
[Config(typeof(MicroBenchmarkConfig))]
public class MembershipEventDiffBenchmarks
{
    private MembershipState _previous = null!;
    private MembershipState _seen = null!;
    private MembershipState _equivalent = null!;
    private MembershipState _leaving = null!;

    [Params(8, 128)]
    public int MemberCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var nodes = Enumerable.Range(0, MemberCount)
            .Select(i => TestMember.Create(new Address("akka.tcp", "system", "127.0.0.1", 3000 + i),
                MemberStatus.Up, uid: i + 1))
            .ToArray();
        var members = nodes.ToImmutableSortedSet();
        var gossip = new Gossip(members);
        var leaving = nodes[0].Copy(MemberStatus.Leaving);

        _previous = new MembershipState(gossip, nodes[0].UniqueAddress);
        _seen = _previous.Seen();
        _equivalent = _previous.Copy(gossip.Copy(members: nodes.ToImmutableSortedSet()));
        _leaving = _previous.Copy(gossip.Copy(members: members.Remove(nodes[0]).Add(leaving)));

        if (!ReferenceEquals(_previous.Members, _seen.Members) || ReferenceEquals(_previous.Members, _equivalent.Members))
            throw new InvalidOperationException("Unexpected member set identity in the benchmark inputs.");
        if (SeenOnly().Count != 0 || EquivalentMembers().Count != 0 || OneMemberLeaving().Single() is not ClusterEvent.MemberLeft)
            throw new InvalidOperationException("Unexpected membership events for the benchmark inputs.");
    }

    [Benchmark]
    public ImmutableList<ClusterEvent.IMemberEvent> SeenOnly() => ClusterEvent.DiffMemberEvents(_previous, _seen);

    [Benchmark]
    public ImmutableList<ClusterEvent.IMemberEvent> EquivalentMembers() => ClusterEvent.DiffMemberEvents(_previous, _equivalent);

    [Benchmark]
    public ImmutableList<ClusterEvent.IMemberEvent> OneMemberLeaving() => ClusterEvent.DiffMemberEvents(_previous, _leaving);
}
