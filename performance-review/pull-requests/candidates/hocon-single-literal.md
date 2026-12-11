# Fast-path a single string element in HOCON value conversion

**Profile-dependent.** `HoconValue.GetString` calls `ConcatString`, which joins and trims every string element. For a single element, read its string directly and preserve trimming, empty conversion and normalization of the literal `null`. Keep the general concatenation path for multiple elements. [HOCON value conversion](../../../src/core/Akka/Configuration/Hocon/HoconValue.cs#L160)

On a parsed config, `GetString` on a three-component key was 1.17–1.28× faster and allocated 168 versus 240 B per call. Run the paired core runners with `--filter '*ConfigLookup*'` to reproduce `ReadSetting`. Repeated lookups drive the benefit. Applications reading settings once during startup may save little overall. [Runner](../../core/README.md) · [Raw samples](../../core/results.csv)

Profile an application's configuration reads and test substitutions, whitespace, empty strings, literal null and concatenated values. PR #5710 concerns the configuration interface, and the existing HOCON benchmarks provide a place for the lookup case. [PR #5710](https://github.com/akkadotnet/akka.net/pull/5710) · [HOCON benchmarks](../../../src/benchmark/Akka.Benchmarks/Hocon/HoconBenchmarks.cs)
