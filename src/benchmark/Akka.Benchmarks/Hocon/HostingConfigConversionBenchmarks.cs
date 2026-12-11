//-----------------------------------------------------------------------
// <copyright file="HostingConfigConversionBenchmarks.cs" company="Akka.NET Project">
//     Copyright (C) 2013-2026 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using Akka.Benchmarks.Configurations;
using Akka.Configuration;
using Akka.Hosting.Configuration;
using BenchmarkDotNet.Attributes;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using static Akka.Benchmarks.Configurations.BenchmarkCategories;

namespace Akka.Benchmarks.Hocon;

[Config(typeof(MicroBenchmarkConfig))]
[BenchmarkCategory(MicroBenchmark, HoconBenchmark)]
public class HostingConfigConversionBenchmarks
{
    private IConfigurationRoot _configuration = null!;

    [Params(0, 5, 150)]
    public int ServiceCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var values = new Dictionary<string, string?>();
        for (var i = 0; i < ServiceCount; i++)
        {
            var path = $"hosts:service_{i}";
            values[$"{path}:enabled"] = "True";
            values[$"{path}:role"] = "worker";
            values[$"{path}:ports:0"] = "123";
            values[$"{path}:ports:1"] = "456";
            values[$"{path}:config.with.dots"] = "example";
        }

        values["ordered:10"] = "ten";
        values["ordered:2"] = "two";
        values["mixed"] = "scalar";
        values["mixed:child"] = "child";
        _configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        var config = ToHocon();
        config.GetStringList("ordered").Should().Equal("two", "ten");
        config.GetString("mixed").Should().Be("scalar");
        config.HasPath("mixed.child").Should().BeFalse();
        for (var i = 0; i < ServiceCount; i++)
        {
            var service = config.GetConfig($"hosts.service-{i}");
            service.GetBoolean("enabled").Should().BeTrue();
            service.GetString("role").Should().Be("worker");
            service.GetIntList("ports").Should().Equal(123, 456);
            service.GetString("config.with.dots").Should().Be("example");
        }
    }

    [Benchmark]
    public Config ToHocon() => _configuration.ToHocon();

    [GlobalCleanup]
    public void Cleanup() => (_configuration as IDisposable)?.Dispose();
}
