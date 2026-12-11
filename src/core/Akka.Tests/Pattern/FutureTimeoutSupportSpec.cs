#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Akka.Pattern;
using Akka.TestKit;
using Xunit;

namespace Akka.Tests.Pattern;

public class FutureTimeoutSupportSpec(ITestOutputHelper output) : AkkaSpec(output)
{
    [Fact(DisplayName = "After propagates the scheduled task's cancellation token")]
    public async Task Should_CancelWithOriginalToken_When_DelayedTaskIsCanceled()
    {
        var scheduler = new TestScheduler(Sys.Settings.Config, Sys.Log);
        var token = new CancellationToken(canceled: true);
        var delayed = FutureTimeoutSupport.After(TimeSpan.FromSeconds(1), scheduler,
            () => Task.FromCanceled<int>(token));
        scheduler.Advance(TimeSpan.FromSeconds(1));
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => delayed.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.Equal(token, error.CancellationToken);
        Assert.True(delayed.IsCanceled);
    }
}
