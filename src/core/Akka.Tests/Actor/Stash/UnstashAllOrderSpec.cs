//-----------------------------------------------------------------------
// <copyright file="UnstashAllOrderSpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable
using System;
using System.Threading.Tasks;
using Akka.Actor;
using Akka.TestKit;
using Xunit;

namespace Akka.Tests.Actor.Stash
{
    public sealed class UnstashAllOrderSpec : AkkaSpec
    {
        public UnstashAllOrderSpec(ITestOutputHelper output) : base(output)
        {
        }

        private sealed class ReplayActor : ReceiveActor, IWithUnboundedStash
        {
            public IStash Stash { get; set; } = null!;

            public ReplayActor(IActorRef observer)
            {
                var replaying = false;
                Receive<int>(value =>
                {
                    if (replaying)
                        observer.Tell((value, Sender));
                    else
                        Stash.Stash();
                });
                Receive<bool>(filtered =>
                {
                    replaying = true;
                    if (filtered)
                        Stash.UnstashAll(envelope => (int)envelope.Message != 2);
                    else
                        Stash.UnstashAll();
                });
                Receive<string>(_ => observer.Tell(Stash.Count));
            }
        }

        [Theory(DisplayName = "UnstashAll should preserve order and senders ahead of later messages")]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Should_ReplayInOrderBeforeLaterMessages_When_UnstashingAll(bool filtered)
        {
            var other = CreateTestProbe();
            var actor = Sys.ActorOf(Props.Create(() => new ReplayActor(TestActor)));
            var timeout = TimeSpan.FromSeconds(3);
            try
            {
                actor.Tell(1, TestActor);
                actor.Tell(2, TestActor);
                actor.Tell(3, other.Ref);
                actor.Tell(filtered, TestActor);
                actor.Tell(4, TestActor);
                actor.Tell("count", TestActor);

                await ExpectMsgAsync((1, TestActor), timeout);
                if (!filtered)
                    await ExpectMsgAsync((2, TestActor), timeout);
                await ExpectMsgAsync((3, other.Ref), timeout);
                await ExpectMsgAsync((4, TestActor), timeout);
                await ExpectMsgAsync(0, timeout);
            }
            finally
            {
                Sys.Stop(actor);
            }
        }
    }
}
