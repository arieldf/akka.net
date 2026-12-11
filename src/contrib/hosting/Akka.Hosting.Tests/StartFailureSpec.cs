using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Akka.Actor;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;
using static FluentAssertions.FluentActions;

namespace Akka.Hosting.Tests;

public class StartFailureSpec
{
    private readonly ITestOutputHelper _output;
    
    public StartFailureSpec(ITestOutputHelper output)
    {
        _output = output;
    }
    
    [Fact]
    public async Task ShouldThrowWhenActorSystemFailedToStart()
    {
        // arrange
        var host = new HostBuilder()
            .ConfigureLogging(builder =>
            {
                builder.ClearProviders();
                builder.AddProvider(new XUnitLoggerProvider(_output, LogLevel.Debug));
            })
            .ConfigureServices(services =>
            {
                services.AddAkka("MySys", (builder, provider) =>
                {
                    builder.AddStartup((_, _) => throw new TestException("BOOM"));
                });
            })
            .Build();

        await Awaiting(async () => await host.StartAsync()).Should()
            .ThrowExactlyAsync<TestException>().WithMessage("BOOM");
    }

    [Fact(DisplayName = "Host shutdown should respect its cancellation token while coordinated shutdown continues")]
    public async Task Should_CancelStopWait_When_ShutdownTaskIsPending()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<Done>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var host = new HostBuilder().ConfigureServices(services =>
        {
            services.AddAkka("PendingShutdown", (builder, _) => builder.WithActors((system, _) =>
                CoordinatedShutdown.Get(system).AddTask(CoordinatedShutdown.PhaseBeforeServiceUnbind, "pending", () =>
                {
                    started.TrySetResult();
                    return release.Task;
                })));
        }).Build();
        await host.StartAsync();
        var service = host.Services.GetServices<IHostedService>().OfType<AkkaHostedService>().Single();
        var system = host.Services.GetRequiredService<ActorSystem>();
        using var cancellation = new CancellationTokenSource();
        try
        {
            var stop = service.StopAsync(cancellation.Token);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(3));
            cancellation.Cancel();
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stop.WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.Equal(cancellation.Token, error.CancellationToken);
        }
        finally
        {
            release.TrySetResult(Done.Instance);
            await system.WhenTerminated.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [Fact(DisplayName = "Startup should preserve its original failure when cleanup exceeds the shutdown deadline")]
    public async Task Should_PreserveStartupFailure_When_ShutdownTaskIsPending()
    {
        var release = new TaskCompletionSource<Done>(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new TestException("startup failed");
        using var host = new HostBuilder().ConfigureServices(services =>
        {
            services.AddAkka("FailedStartup", (builder, _) =>
            {
                builder.AddHocon("akka.coordinated-shutdown.phases.before-service-unbind.timeout = 30s", HoconAddMode.Prepend);
                builder.AddStartup((system, _) =>
                {
                    CoordinatedShutdown.Get(system).AddTask(CoordinatedShutdown.PhaseBeforeServiceUnbind, "pending", () => release.Task);
                    throw failure;
                });
            });
        }).Build();
        try
        {
            var error = await Assert.ThrowsAsync<TestException>(() => host.StartAsync().WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Same(failure, error);
            Assert.False(release.Task.IsCompleted);
        }
        finally
        {
            release.TrySetResult(Done.Instance);
            await host.Services.GetRequiredService<ActorSystem>().WhenTerminated.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    private class TestException: Exception
    {
        public TestException(string? message) : base(message)
        {
        }
    }
}