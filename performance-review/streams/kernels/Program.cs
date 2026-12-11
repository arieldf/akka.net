// Isolated kernels extracted from Akka.NET commit 33d9226f.
// Both variants omit graph scheduling and actor delivery. Input creation is untimed.
using System.Buffers;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Text;

internal static class Program
{
    private static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.WriteLine("case\tvariant\tround\trepetitions\tns/op\tbytes/op\tchecksum");
        foreach (var size in new[] { 16, 256 })
        {
            Run($"sliding-{size}-512", () => Sliding(size, false), () => Sliding(size, true));
        }

        foreach (var count in new[] { 100, 10000 })
        {
            Run($"sink-seq-{count}", () => Seq(count, false), () => Seq(count, true));
        }

        foreach (var lines in new[] { 1, 4 })
        {
            var paragraph = string.Join("\n", Enumerable.Repeat(new string('a', 80), lines)) + "\n\n";
            var input = new ReadOnlySequence<byte>(Encoding.ASCII.GetBytes(paragraph));
            Run($"delimiter-{lines}-lines", () => Delimiter(input, false), () => Delimiter(input, true));
        }

        var data = new byte[4 * 1024 * 1024 + 23];
        new Random(287).NextBytes(data);
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(file, data);
            Run("file-publisher-4MiB-8KiB", () => FileRead(file, false), () => FileRead(file, true));
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static void Run(string name, Func<long> before, Func<long> after)
    {
        long expected = before();
        if (after() != expected) throw new Exception($"Mismatched results for {name}");
        int repetitions = 1;
        while (Sample(before, repetitions, expected).Nanos * repetitions < 35_000_000)
            repetitions *= 2;

        // Warm both implementations; order alternates between rounds.
        Sample(before, repetitions, expected);
        Sample(after, repetitions, expected);
        for (int round = 1; round <= 9; ++round)
        {
            for (int trial = 0; trial < 2; ++trial)
            {
                bool baseline = (round + trial) % 2 == 1;
                var sample = Sample(baseline ? before : after, repetitions, expected);
                Console.WriteLine($"{name}\t{(baseline ? "baseline" : "candidate")}\t{round}\t{repetitions}\t{sample.Nanos:F1}\t{sample.Bytes:F1}\t{expected}");
            }
        }
    }

    private static (double Nanos, double Bytes) Sample(Func<long> f, int n, long expected)
    {
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < n; ++i)
        {
            if (f() != expected) throw new Exception("Outputs diverged");
        }
        return (Stopwatch.GetElapsedTime(start).TotalNanoseconds / n,
            (GC.GetAllocatedBytesForCurrentThread() - allocated) / (double)n);
    }

    // Sliding<T>.Logic.OnPush, default step=1. Emit 512 windows after an initial fill.
    // Indexing both ends of the held immutable snapshot is part of both timings.
    private static long Sliding(int width, bool candidate)
    {
        IImmutableList<int> window = ImmutableList<int>.Empty;
        long checksum = 0;
        for (int i = 0; i < width + 511; i++)
        {
            window = window.Add(i);
            if (window.Count < width) continue;
            if (window.Count > width)
                window = candidate ? window.RemoveAt(0) : window.Skip(1).ToImmutableList();
            checksum += window[0] + window[width - 1];
        }
        return checksum;
    }

    // SeqStage<T>.Logic.OnPush + OnUpstreamFinish, including ToImmutable().
    private static long Seq(int count, bool candidate)
    {
        IImmutableList<int> result;
        if (candidate)
        {
            var builder = ImmutableList.CreateBuilder<int>();
            for (int i = 0; i < count; i++) builder.Add(i);
            result = builder.ToImmutable();
        }
        else
        {
            result = ImmutableList<int>.Empty;
            for (int i = 0; i < count; i++) result = result.Add(i);
        }
        long checksum = 17;
        foreach (int x in result) checksum = unchecked(checksum * 31 + x);
        return checksum;
    }

    // DelimiterFramingStage.DoParse. Ordinary paragraphs with blank-line separators.
    private static long Delimiter(ReadOnlySequence<byte> input, bool candidate)
    {
        int from = 0;
        ReadOnlySpan<byte> pattern = "\n\n"u8;
        while (from < input.Length)
        {
            var reader = new SequenceReader<byte>(input);
            if (from > 0) reader.Advance(from);
            if (!reader.TryAdvanceTo(pattern[0], false)) return -1;
            int match = (int)reader.Consumed;
            if (match + pattern.Length > input.Length) return -1;
            var verifier = new SequenceReader<byte>(input);
            if (match > 0) verifier.Advance(match);
            if (verifier.IsNext(pattern, false)) return match;
            from = candidate ? match + 1 : from + 1;
        }
        return -1;
    }

    // FilePublisher's read-ahead and drain operations, retaining its count <= max
    // threshold, per-chunk scratch-buffer copy, and separate read and signal phases.
    // A real FileStream reads a warm file in both variants. Demand is unlimited.
    private static long FileRead(string file, bool candidate)
    {
        const int chunkSize = 8192;
        const int max = 16;
        using var stream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        var scratch = new byte[chunkSize];
        bool eof = false;
        long checksum = 17;

        void Consume(ReadOnlySequence<byte> bytes)
        {
            checksum = unchecked(31 * checksum + bytes.FirstSpan[0] + bytes.FirstSpan[^1] + bytes.Length);
        }

        ReadOnlySequence<byte> ReadChunk()
        {
            int read = stream.Read(scratch, 0, chunkSize);
            if (read == 0)
            {
                eof = true;
                return default;
            }
            var copy = new byte[read];
            Array.Copy(scratch, 0, copy, 0, read);
            return new ReadOnlySequence<byte>(copy);
        }

        IImmutableList<ReadOnlySequence<byte>> Fill(IImmutableList<ReadOnlySequence<byte>> chunks)
        {
            if (chunks.Count > max) return chunks;
            var chunk = ReadChunk();
            return eof ? chunks : Fill(chunks.Add(chunk));
        }

        IImmutableList<ReadOnlySequence<byte>> Drain(IImmutableList<ReadOnlySequence<byte>> chunks)
        {
            if (chunks.Count == 0) return chunks;
            Consume(chunks.First());
            return Drain(chunks.RemoveAt(0));
        }

        if (candidate)
        {
            var chunks = new Queue<ReadOnlySequence<byte>>();
            while (!eof || chunks.Count > 0)
            {
                while (chunks.TryDequeue(out var chunk)) Consume(chunk);
                while (!eof && chunks.Count <= max)
                {
                    var next = ReadChunk();
                    if (!eof) chunks.Enqueue(next);
                }
            }
        }
        else
        {
            IImmutableList<ReadOnlySequence<byte>> chunks = ImmutableList<ReadOnlySequence<byte>>.Empty;
            while (!eof || chunks.Count > 0)
            {
                chunks = Drain(chunks);
                if (!eof) chunks = Fill(chunks);
            }
        }
        return checksum;
    }
}
