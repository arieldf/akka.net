//-----------------------------------------------------------------------
// <copyright file="AwaitAssertTests.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;
using Xunit.Sdk;
using static FluentAssertions.FluentActions;

namespace Akka.TestKit.Tests.TestKitBaseTests
{
    public class AwaitAssertTests : TestKit.Xunit.TestKit
    {
        public AwaitAssertTests() : base("akka.test.timefactor=2")
        {
        }

        [Fact(DisplayName = "AwaitAssert should honor its deadline while an asynchronous assertion is pending")]
        public async Task Should_TimeOut_When_AsyncAssertionIsPending()
        {
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                var result = AwaitAssertAsync(() => pending.Task, TimeSpan.FromMilliseconds(50));
                await Assert.ThrowsAsync<TimeoutException>(() => result.WaitAsync(TimeSpan.FromSeconds(5)));
                Assert.True(result.IsCompleted);
            }
            finally
            {
                pending.TrySetResult();
            }
        }

        [Fact(DisplayName = "AwaitAssert should return the last failure when a subsequent assertion hangs")]
        public async Task Should_ReturnLastFailure_When_RetryIsPendingAtDeadline()
        {
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var failure = new InvalidOperationException("assertion failed");
            var attempts = 0;
            try
            {
                var result = AwaitAssertAsync(() => ++attempts == 1 ? Task.FromException(failure) : pending.Task,
                    TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(5));
                var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => result.WaitAsync(TimeSpan.FromSeconds(5)));
                Assert.Same(failure, actual);
                Assert.Equal(2, attempts);
            }
            finally
            {
                pending.TrySetResult();
            }
        }

        [Fact(DisplayName = "AwaitAssert should observe caller cancellation during a pending assertion")]
        public async Task Should_Cancel_When_AsyncAssertionIsPending()
        {
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var cancellation = new CancellationTokenSource();
            try
            {
                var result = AwaitAssertAsync(() => pending.Task, TimeSpan.FromSeconds(10), cancellationToken: cancellation.Token);
                cancellation.Cancel();
                var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result.WaitAsync(TimeSpan.FromSeconds(5)));
                Assert.Equal(cancellation.Token, error.CancellationToken);
            }
            finally
            {
                pending.TrySetResult();
            }
        }

        [Fact]
        public async Task AwaitAssertAsync_must_not_throw_any_exception_when_assertion_is_valid()
        {
            await AwaitAssertAsync(() => Assert.Equal("foo", "foo"));
        }

        [Fact]
        public async Task AwaitAssertAsync_with_async_delegate_must_not_throw_any_exception_when_assertion_is_valid()
        {
            await AwaitAssertAsync(() =>
            {
                Assert.Equal("foo", "foo");
                return Task.CompletedTask;
            });
        }

        [Fact]
        public async Task AwaitAssertAsync_must_throw_exception_when_assertion_is_invalid()
        {
            await Awaiting(async () =>
                    await AwaitAssertAsync(() => Assert.Equal("foo", "bar"), TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(300)))
                .Should().ThrowAsync<EqualException>();
        }
        
        [Fact]
        public async Task AwaitAssertAsync_with_async_delegate_must_throw_exception_when_assertion_is_invalid()
        {
            await Awaiting(async () => await AwaitAssertAsync(() =>
                {
                    Assert.Equal("foo", "bar");
                    return Task.CompletedTask;
                }, TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(300)))
                .Should().ThrowAsync<EqualException>();
        }
    }
}

