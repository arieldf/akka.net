#nullable enable
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Akka.MultiNode.TestAdapter.Internal.Persistence
{
    internal static class TestLogFile
    {
        internal static async Task WriteAsync(string path, bool append, Action<TextWriter> write,
            CancellationToken cancellationToken = default)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            FileStream stream;
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    stream = File.Open(path, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
                    break;
                }
                catch (IOException) when (attempt < 3)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
                }
            }

            // Retry opening a busy file, but never replay data after a partial write.
            using (stream)
            using (var writer = new StreamWriter(stream))
                write(writer);
        }
    }
}
