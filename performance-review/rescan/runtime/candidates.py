"""Make experimental copies of the two source files in the build's intermediate directory."""
import sys
from pathlib import Path

review = Path(__file__).resolve().parent
root = review.parents[2]
output = Path(sys.argv[1])
output.mkdir(parents=True, exist_ok=True)


def replace(source, before, after):
    if source.count(before) != 1:
        raise ValueError(f"Expected one occurrence of {before!r}")
    return source.replace(before, after)


def load(relative):
    return (root / relative).read_text(encoding="utf-8-sig")


dns = load("src/core/Akka/IO/SimpleDnsCache.cs")
dns = replace(dns, "namespace Akka.IO", "using System.Collections.Immutable;\nusing Akka.IO;\n\nnamespace Experiments")
dns = replace(dns,
              "new SortedSet<ExpiryEntry>(ExpiryEntryComparer.Instance), new Dictionary<string, CacheEntry>()",
              "ImmutableSortedSet.Create<ExpiryEntry>(ExpiryEntryComparer.Instance), ImmutableDictionary<string, CacheEntry>.Empty")
dns = dns.replace("private readonly SortedSet<ExpiryEntry>", "private readonly ImmutableSortedSet<ExpiryEntry>")
dns = dns.replace("private readonly Dictionary<string, CacheEntry>", "private readonly ImmutableDictionary<string, CacheEntry>")
dns = replace(dns, "Cache(SortedSet<ExpiryEntry> queue, Dictionary<string, CacheEntry> cache",
              "Cache(ImmutableSortedSet<ExpiryEntry> queue, ImmutableDictionary<string, CacheEntry> cache")
dns = replace(dns,
'''                var cache = new Dictionary<string, CacheEntry>(_cache);

                cache[answer.Name] = new CacheEntry(answer, until);''',
'''                var cache = _cache.SetItem(answer.Name, new CacheEntry(answer, until));''')
dns = replace(dns, "new SortedSet<ExpiryEntry>(_queue, ExpiryEntryComparer.Instance) { new(answer.Name, until) }",
              "_queue.Add(new ExpiryEntry(answer.Name, until))")
dns = replace(dns, "new SortedSet<ExpiryEntry>(_queue, ExpiryEntryComparer.Instance);", "_queue;")
dns = replace(dns, "Dictionary<string, CacheEntry>? cache = null;", "var cache = _cache;")
dns = replace(dns, "queue.Remove(expired);", "queue = queue.Remove(expired);")
dns = replace(dns, "cache ??= new Dictionary<string, CacheEntry>(_cache);\n                        cache.Remove(expired.Name);",
              "cache = cache.Remove(expired.Name);")
dns = replace(dns, "cache ?? _cache", "cache")
(output / "DnsCandidate.cs").write_text(dns)

test = load("src/core/Akka.TestKit/TestScheduler.cs")
test = replace(test, "namespace Akka.TestKit", "namespace Akka.Experiments")
test = replace(test, "private long _nowTicks;", """private long _nowTicks;

        // A lower bound on the earliest scheduled tick. All access is under _gate.
        // Keep this bound valid during reentrant callbacks, including after an interrupted Advance.
        private long _earliestDue = long.MaxValue;""")
test = replace(test, "var dueKeys = _scheduledWork.Keys.Where(k => k <= now.UtcTicks).OrderBy(k => k).ToList();",
'''if (now.UtcTicks < _earliestDue)
                    return;

                var dueKeys = new List<long>();
                _earliestDue = long.MaxValue;
                foreach (var key in _scheduledWork.Keys)
                {
                    _earliestDue = Math.Min(key, _earliestDue);
                    if (key <= now.UtcTicks)
                        dueKeys.Add(key);
                }
                dueKeys.Sort();''')
test = replace(test, "var tickItems = _scheduledWork.GetOrAdd",
               "_earliestDue = Math.Min(_earliestDue, scheduledTime);\n                var tickItems = _scheduledWork.GetOrAdd")
(output / "SchedulerCandidate.cs").write_text(test)
