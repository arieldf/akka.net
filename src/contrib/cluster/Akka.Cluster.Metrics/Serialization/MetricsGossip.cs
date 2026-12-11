//-----------------------------------------------------------------------
// <copyright file="MetricsGossip.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Akka.Annotations;
using Akka.Util;

namespace Akka.Cluster.Metrics.Serialization
{
    /// <summary>
    /// INTERNAL API
    ///
    /// Metrics gossip message
    /// </summary>
    [InternalApi]
    public sealed class MetricsGossip
    {
        public IImmutableSet<NodeMetrics> Nodes { get; }

        /// <summary>
        /// Empty metrics gossip
        /// </summary>
        public static readonly MetricsGossip Empty = new(ImmutableHashSet<NodeMetrics>.Empty);

        public MetricsGossip(IImmutableSet<NodeMetrics> nodes)
        {
            Nodes = nodes;
        }
        
        /// <summary>
        /// Removes nodes if their correlating node ring members are not <see cref="MemberStatus"/> `Up`.
        /// </summary>
        public MetricsGossip Remove(Actor.Address node)
        {
            return new MetricsGossip(Nodes.Where(n => !n.Address.Equals(node)).ToImmutableHashSet(NodeMetricsComparer.Instance));
        }

        /// <summary>
        /// Only the nodes that are in the `includeNodes` Set.
        /// </summary>
        public MetricsGossip Filter(IImmutableSet<Actor.Address> includeNodes)
        {
            return new MetricsGossip(Nodes.Where(n => includeNodes.Contains(n.Address)).ToImmutableHashSet(NodeMetricsComparer.Instance));
        }

        /// <summary>
        ///  Adds new remote <see cref="NodeMetrics"/> and merges existing from a remote gossip.
        /// </summary>
        public MetricsGossip Merge(MetricsGossip otherGossip)
        {
            var nodes = Nodes;
            foreach (var remote in otherGossip.Nodes)
            {
                if (!nodes.TryGetValue(remote, out var current))
                    nodes = nodes.Add(remote);
                else if (remote.Timestamp > current.Timestamp)
                    nodes = nodes.Remove(current).Add(current.Merge(remote));
            }

            return ReferenceEquals(nodes, Nodes) ? this : new MetricsGossip(nodes);
        }

        /// <summary>
        /// Adds new local <see cref="NodeMetrics"/>, or merges an existing.
        /// </summary>
        public static MetricsGossip operator +(MetricsGossip gossip, NodeMetrics newNodeMetrics)
        {
            var existingMetrics = gossip.NodeMetricsFor(newNodeMetrics.Address);
            if (existingMetrics.HasValue)
                return new MetricsGossip(gossip.Nodes.Remove(existingMetrics.Value).Add(existingMetrics.Value.Update(newNodeMetrics)));

            return new MetricsGossip(gossip.Nodes.Add(newNodeMetrics));
        }

        /// <summary>
        /// Gets node metrics for given node address
        /// </summary>
        public Option<NodeMetrics> NodeMetricsFor(Actor.Address address)
        {
            var node = Nodes.FirstOrDefault(m => m.Address.Equals(address));
            return node is not null ? Option<NodeMetrics>.Create(node) : Option<NodeMetrics>.None;
        }
    }
}
