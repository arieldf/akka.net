## Change

Akka.Hosting's `ToHocon` requested child keys twice at a leaf or array and three times at an object. The adapter now enumerates the provider once per section and reuses those children to classify and populate the HOCON value. A later conversion reads the current children again.

A section with all-numeric child keys still becomes an array in numeric order, even if the section also has a scalar value. Equal indices keep the provider's order. A scalar takes precedence when a section has named children. Sections with named children and no scalar become objects.

## Measurements

The benchmark calls public `ToHocon` on a single in-memory configuration provider. The smallest input has four keys. The other inputs add five or 150 service sections, each containing a boolean, a role, two ports and a dotted key. Setup checks the converted values before timing.

At 150 service sections, conversion was 2.22× as fast and allocated 39% less in both pairs. BenchmarkDotNet measured the public call in opposite process orders on .NET 10.0.14, macOS x64. Times and managed bytes per call are shown as parent → change. Each timing measures the conversion call used during host configuration.

| Service sections added | Time, first pair | Time, reverse pair | B/op, first pair | B/op, reverse pair |
|---:|---:|---:|---:|---:|
| 0 | 4.33 µs → 3.31 µs | 5.38 µs → 3.08 µs | 6,936 → 4,952 | 6,936 → 4,952 |
| 5 | 89.00 µs → 49.30 µs | 88.95 µs → 47.09 µs | 77,764 → 47,826 | 77,764 → 47,826 |
| 150 | 18.04 ms → 8.11 ms | 17.53 ms → 7.88 ms | 2,109,060 → 1,277,328 | 2,108,580 → 1,277,283 |

All 165 tests in Akka.Hosting.Tests passed in Release.

## Verification

The new tests call `GetSection(...).ToHocon(...)` with key normalization enabled and disabled. They cover sparse and tied numeric keys, scalar and child precedence, dotted paths, boolean and empty values, and a second conversion after adding a child.

```sh
dotnet test src/contrib/hosting/Akka.Hosting.Tests/Akka.Hosting.Tests.csproj -c Release
```

To compare both implementations, start at the PR commit. The detached worktree uses the same fixture and the adapter from the PR's parent.

```sh
git worktree add --detach ../akka-hosting-baseline HEAD
git -C ../akka-hosting-baseline restore --source='HEAD^' -- src/contrib/hosting/Akka.Hosting/Configuration/ConfigurationHoconAdapter.cs
(
  cd ../akka-hosting-baseline &&
  dotnet run -c Release --project src/benchmark/Akka.Benchmarks -- --filter '*HostingConfigConversionBenchmarks*'
)
dotnet run -c Release --project src/benchmark/Akka.Benchmarks -- --filter '*HostingConfigConversionBenchmarks*'
```
