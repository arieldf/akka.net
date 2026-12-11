#nullable enable
using System;
using System.IO;
using System.Threading.Tasks;
using Akka.MultiNode.TestAdapter.Internal.Persistence;
using Xunit;

namespace Akka.MultiNode.TestAdapter.Tests.Internal
{
    public sealed class TestLogFileSpec
    {
        [Fact(DisplayName = "A locked node log is retried and appends once after release")]
        public async Task Should_AppendOnce_When_LogBecomesAvailable()
        {
            var path = Path.GetTempFileName();
            try
            {
                await File.WriteAllTextAsync(path, "before");
                Task saving;
                using (File.Open(path, FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    saving = TestLogFile.WriteAsync(path, true, writer => writer.Write(" after"));
                    Assert.False(saving.IsCompleted);
                }
                await saving.WaitAsync(TimeSpan.FromSeconds(3));
                Assert.Equal("before after", await File.ReadAllTextAsync(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact(DisplayName = "Persistently locked node logs report their I/O error")]
        public async Task Should_ReportFailure_When_LogRemainsLocked()
        {
            var path = Path.GetTempFileName();
            try
            {
                using var held = File.Open(path, FileMode.Open, FileAccess.Write, FileShare.None);
                await Assert.ThrowsAsync<IOException>(() =>
                    TestLogFile.WriteAsync(path, false, writer => writer.Write("result"))
                        .WaitAsync(TimeSpan.FromSeconds(3)));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
