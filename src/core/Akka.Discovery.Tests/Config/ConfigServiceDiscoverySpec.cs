//-----------------------------------------------------------------------
// <copyright file="ConfigServiceDiscoverySpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

using System.Threading.Tasks;
using Akka.Configuration;
using FluentAssertions;
using FluentAssertions.Extensions;
using Xunit;

namespace Akka.Discovery.Tests.Config
{
    public class ConfigServiceDiscoverySpec : TestKit.Xunit.TestKit
    {
        private static Configuration.Config Config => ConfigurationFactory.ParseString(@"
            akka {
                loglevel = DEBUG
                discovery {
                    method = config
                    config {
                        services {
                            service1 {
                                endpoints = [
                                    ""cat:1233"",
                                    ""dog""
                                ]
                            }
                            ipv6 {
                                endpoints = [""[2001:db8::1]:8558"", ""::1"", ""[fe80::10]"", ""2001:db8::443""]
                            }
                            service2 {
                                endpoints = []
                            }
                        }
                    }
                }
            }");

        private readonly ServiceDiscovery _discovery;

        public ConfigServiceDiscoverySpec()
            : base(Config, "ConfigDiscoverySpec")
        {
            _discovery = Discovery.Get(Sys).Default;
        }

        [Fact(DisplayName = "Config discovery should preserve IPv6 addresses and bracketed ports")]
        public async Task Should_ResolveIpv6Targets_When_EndpointsUseIpv6Literals()
        {
            var result = await _discovery.Lookup("ipv6", 100.Milliseconds());
            result.Addresses.Should().Equal(
                new ServiceDiscovery.ResolvedTarget("2001:db8::1", 8558),
                new ServiceDiscovery.ResolvedTarget("::1"),
                new ServiceDiscovery.ResolvedTarget("fe80::10"),
                new ServiceDiscovery.ResolvedTarget("2001:db8::443"));
        }

        [Fact]
        public async Task Config_discovery_must_load_from_config()
        {
            var result = await _discovery.Lookup("service1", 100.Milliseconds());
            result.ServiceName.Should().Be("service1");
            result.Addresses.Should().Contain(new[]
            {
                new ServiceDiscovery.ResolvedTarget("cat", 1233),
                new ServiceDiscovery.ResolvedTarget("dog")
            });
        }

        [Fact]
        public async Task Config_discovery_must_return_no_resolved_targets_if_not_in_config()
        {
            var result = await _discovery.Lookup("dontexist", 100.Milliseconds());
            result.ServiceName.Should().Be("dontexist");
            result.Addresses.Should().BeEmpty();
        }
    }
}
