#nullable enable
using System;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.Cluster.Tools.Client;
using Akka.TestKit;
using Xunit;

namespace Akka.Cluster.Tools.Tests.ClusterClient;

public sealed class ClusterClientDiscoveryShutdownSpec : AkkaSpec
{
    public ClusterClientDiscoveryShutdownSpec(ITestOutputHelper output) : base(@"
        akka.coordinated-shutdown {
            phases.before-service-unbind.recover = off
            terminate-actor-system = off
            run-by-actor-system-terminate = off
        }
        akka.cluster.client.discovery {
            method = config
            service-name = empty-discovery
        }", output)
    {
    }

    [Fact(DisplayName = "Stopping discovery before shutdown releases its cancellation registration")]
    public async Task Should_CompleteShutdown_When_DiscoveryAlreadyStopped()
    {
        var settings = ClusterClientSettings.Create(Sys);
        var client = Sys.ActorOf(Props.Create(() => new ClusterClientDiscovery(settings)));
        await WatchAsync(client);
        var identity = await client.Ask<ActorIdentity>(new Identify("ready"), TimeSpan.FromSeconds(3));
        Assert.Equal(client, identity.Subject);
        Sys.Stop(client);
        await ExpectTerminatedAsync(client, TimeSpan.FromSeconds(3));
        await CoordinatedShutdown.Get(Sys).Run(CoordinatedShutdown.UnknownReason.Instance)
            .WaitAsync(TimeSpan.FromSeconds(5));
    }
}
