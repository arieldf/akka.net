//-----------------------------------------------------------------------
// <copyright file="ExternalShardAllocation.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Akka.Actor;

namespace Akka.Cluster.Sharding.External
{
    using ShardId = String;

    /// <summary>
    /// API May Change
    /// </summary>
    public sealed class ExternalShardAllocation : IExtension
    {
        public static ExternalShardAllocation Get(ActorSystem system)
        {
            return system.WithExtension<ExternalShardAllocation, ExternalShardAllocationExtensionProvider>();
        }

        private readonly ExtendedActorSystem _system;
        private readonly ConcurrentDictionary<string, IExternalShardAllocationClient> _clients = new();

        private readonly Dictionary<string, IActorRef> _stateActors = new();

        internal IActorRef StateActorFor(string typeName, Props props)
        {
            lock (_stateActors)
            {
                if (!_stateActors.TryGetValue(typeName, out var stateActor))
                {
                    stateActor = _system.SystemActorOf(props, $"external-allocation-state-{typeName}");
                    _stateActors.Add(typeName, stateActor);
                }

                return stateActor;
            }
        }

        public ExternalShardAllocation(ExtendedActorSystem system)
        {
            _system = system;
        }

        public IExternalShardAllocationClient ClientFor(string typeName) => Client(typeName);

        private IExternalShardAllocationClient Client(string typeName)
        {
            return _clients.GetOrAdd(typeName, key => new Internal.ExternalShardAllocationClientImpl(_system, key));
        }
    }

    public class ExternalShardAllocationExtensionProvider : ExtensionIdProvider<ExternalShardAllocation>
    {
        /// <summary>
        /// Creates the external shard-allocation extension for an actor system.
        /// </summary>
        /// <param name="system">The extended actor system that owns the extension.</param>
        /// <returns>The new external shard-allocation extension.</returns>
        public override ExternalShardAllocation CreateExtension(ExtendedActorSystem system)
        {
            var extension = new ExternalShardAllocation(system);
            return extension;
        }
    }
}
