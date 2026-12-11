# In-memory reminder overview and hosting configuration conversion

Both branches contain a single commit on upstream `b39399c4c2a6034a283a906e67f3ef6a82e23738`. The baseline and candidate used the same benchmark assembly and dependencies. We replaced only the production DLL for the baseline and verified its SHA-256 against a separate Release build of the parent. [Independent branch scopes](../pull-requests/verification.md)

BenchmarkDotNet 0.15.8 ran on macOS Tahoe 26.2 (25C56) [Darwin 25.2.0], X64, .NET 10.0.14, SDK 10.0.403. Each workload used a fresh process for each build. The first pair ran baseline then candidate, and the second reversed the order. The other reviewer held builds and tests during those runs. The in-process toolchain used five warmups and eight measurement iterations with a 100 ms target. The tables give arithmetic mean time and managed bytes per public call. Both columns present baseline → candidate. The CSV includes the mean, median, standard deviation, allocations and each retained iteration. [Raw measurements](reminder-overview-hosting.csv)

## In-memory reminders

The in-memory provider reads one concurrent dictionary values snapshot on every call. The patch obtains the active count and earliest due time in that pass. The scheduler reads both values at startup, after successful scheduling, and after cancellations. Setup seeded the actual store with 0, 10, 1,000 and 25,000 pending rows, of which 0, 8, 834 and 20,834 were active. The benchmark measures an overview lookup with no competing writer. [Production method](../../src/contrib/reminders/Akka.Reminders/Storage/InMemoryReminderStorage.cs) · [Fixture](../../src/contrib/reminders/Akka.Reminders.Benchmarks/InMemoryReminderOverviewBenchmarks.cs)

| Pending rows seeded | Time, first pair | Time, reverse pair | B/op, first pair | B/op, reverse pair |
|---:|---:|---:|---:|---:|
| 0 | 340.4 ns → 268.4 ns | 364.7 ns → 273.6 ns | 376 → 104 | 376 → 104 |
| 10 | 672.7 ns → 404.2 ns | 630.4 ns → 410.9 ns | 1,040 → 264 | 1,040 → 264 |
| 1,000 | 92.49 µs → 42.57 µs | 112.21 µs → 38.33 µs | 38,708 → 8,185 | 38,707 → 8,185 |
| 25,000 | 4.26 ms → 1.18 ms | 7.26 ms → 1.07 ms | 993,614 → 200,808 | 976,992 → 200,808 |

At 25,000 seeded reminders, the parent took 3.60× as long per call in the first pair and 6.78× as long in reverse process order. The baseline varied substantially across processes. Managed allocation fell by 79–80%.

## Hosting configuration

The hosting adapter reads a section’s children from its provider once during conversion. The benchmark measures the public `IConfiguration.ToHocon()` against one Microsoft in-memory configuration provider. The zero-service control contains four fixed entries. Other cases add five entries per service, including a boolean, an array and a dotted key. Provider implementation and configuration shape affect how much this saves at startup. [Production method](../../src/contrib/hosting/Akka.Hosting/Configuration/ConfigurationHoconAdapter.cs) · [Fixture](../../src/benchmark/Akka.Benchmarks/Hocon/HostingConfigConversionBenchmarks.cs)

| Service sections added | Time, first pair | Time, reverse pair | B/op, first pair | B/op, reverse pair |
|---:|---:|---:|---:|---:|
| 0 | 4.33 µs → 3.31 µs | 5.38 µs → 3.08 µs | 6,936 → 4,952 | 6,936 → 4,952 |
| 5 | 89.00 µs → 49.30 µs | 88.95 µs → 47.09 µs | 77,764 → 47,826 | 77,764 → 47,826 |
| 150 | 18.04 ms → 8.11 ms | 17.53 ms → 7.88 ms | 2,109,060 → 1,277,328 | 2,108,580 → 1,277,283 |

At 150 service sections, conversion was 2.22× as fast and allocated 39% less in both pairs.

## Release verification

All 119 focused in-memory storage, overview, scheduler and model tests passed. All 165 tests in Akka.Hosting.Tests passed. The build containing all eleven performance changes passed all 36 API approval and compatibility tests. Those tests cover the hosting API. The reminder tests exercise the storage contract. [Reminder tests and independent reproduction](../pull-requests/ready/reminder-overview.md) · [Hosting tests and independent reproduction](../pull-requests/ready/hosting-config-conversion.md)

```sh
dotnet test -c Release src/contrib/reminders/Akka.Reminders.Tests --filter 'FullyQualifiedName~InMemoryReminderStorageSpecs|FullyQualifiedName~ReminderOverviewSpecs|FullyQualifiedName~LocalReminderSpecs|FullyQualifiedName~ModelRegressionSpecs|FullyQualifiedName~RecurringConformanceSpecs'
dotnet test -c Release src/contrib/hosting/Akka.Hosting.Tests
dotnet test -c Release src/core/Akka.API.Tests
```

Build the benchmark once at the feature commit. Copy its output into two directories. Replace the indicated production assembly in the baseline copy with a Release build from the parent. Run each workload once per copy and reverse the order for the second pair. Set `artifacts` to a fresh output directory for each invocation.

```sh
dotnet Akka.Reminders.Benchmarks.dll --in-memory-overview --filter '*InMemoryReminderOverviewBenchmarks.GetRemindersOverview' --inProcess --warmupCount 5 --iterationCount 8 --iterationTime 100 --exporters json --artifacts "$artifacts"
dotnet Akka.Benchmarks.dll --filter '*HostingConfigConversionBenchmarks.ToHocon' --inProcess --warmupCount 5 --iterationCount 8 --iterationTime 100 --exporters json --artifacts "$artifacts"
```

| Production assembly | Feature commit | Parent DLL SHA-256 | Feature DLL SHA-256 |
|---|---|---|---|
| `Akka.Reminders.dll` | `823aae0d84df` | `ee7637c3b879a57550beae7459a83aba23b3de6828ab4a178097787ce94f4c71` | `6dded97d7234a4cdb1bb70567c146a3c2035e2226a0c3c184ff28aae4f5df066` |
| `Akka.Hosting.dll` | `09a0500e8304` | `a03d2da0f4dfec170148875a42d75fabe628c701098c20df1089048ebcdd3544` | `3fbe9a337e074e167df061152d8c08dd2567799aeefafd817d2fa10fa1cc0dde` |
