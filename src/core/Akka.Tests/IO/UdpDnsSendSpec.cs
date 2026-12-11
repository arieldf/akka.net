// -----------------------------------------------------------------------
// Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
// -----------------------------------------------------------------------

#nullable enable

using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.IO;
using Akka.TestKit;
using FluentAssertions;
using Xunit;

namespace Akka.Tests.IO;

public sealed class UdpDnsSendSpec : AkkaSpec
{
    public sealed class ResolverProvider : IDnsProvider
    {
        public DnsBase Cache { get; } = new Resolver();
        public Type ActorClass => typeof(InetAddressDnsResolver);
        public Type ManagerClass => typeof(SimpleDnsManager);
    }

    private sealed class Resolver : SimpleDnsCache
    {
        public override Akka.IO.Dns.Resolved? Resolve(string name, ActorSystem system, IActorRef sender)
        {
            sender.Tell(name == "missing.test"
                ? new Akka.IO.Dns.Resolved(name, new SocketException((int)SocketError.HostNotFound))
                : new Akka.IO.Dns.Resolved(name, new[] { IPAddress.Loopback }, Array.Empty<IPAddress>()));
            return null;
        }
    }

    public UdpDnsSendSpec(ITestOutputHelper output)
        : base(@"akka.io.dns.inet-address.provider-object = ""Akka.Tests.IO.UdpDnsSendSpec+ResolverProvider, Akka.Tests""", output)
    {
    }

    [Fact(DisplayName = "Should fail an unresolved UDP send and accept the next resolved send")]
    public async Task Should_ReleasePendingSend_When_DnsLookupFails()
    {
        var receiver = CreateTestProbe();
        receiver.Send(Sys.Udp(), new Udp.Bind(receiver.Ref, new IPEndPoint(IPAddress.Loopback, 0)));
        var bound = await receiver.ExpectMsgAsync<Udp.Bound>(TimeSpan.FromSeconds(3));
        var port = ((IPEndPoint)bound.LocalAddress).Port;
        var probe = CreateTestProbe();
        probe.Send(Sys.Udp(), Udp.SimpleSender.Instance);
        await probe.ExpectMsgAsync<Udp.SimpleSenderReady>(TimeSpan.FromSeconds(3));
        var sender = probe.LastSender;

        var invalid = Udp.Send.Create(new byte[] { 1 }, new DnsEndPoint("missing.test", port));
        probe.Send(sender, invalid);
        var failed = await probe.ExpectMsgAsync<Udp.CommandFailed>(TimeSpan.FromSeconds(3));
        failed.Cmd.Should().BeSameAs(invalid);

        probe.Send(sender, Udp.Send.Create(new byte[] { 42 }, new DnsEndPoint("loopback.test", port)));
        var received = await receiver.ExpectMsgAsync<Udp.Received>(TimeSpan.FromSeconds(3));
        received.Data.ToArray().Should().Equal(42);
    }
}
