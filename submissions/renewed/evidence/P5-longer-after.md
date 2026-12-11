```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.2 (25C56) [Darwin 25.2.0]
Unknown processor
.NET SDK 10.0.403
  [Host] : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  IterationCount=8  IterationTime=150ms
WarmupCount=3

```
| Method       | Messages | Mean         | Error       | StdDev      | Gen0    | Gen1    | Gen2    | Allocated |
|------------- |--------- |-------------:|------------:|------------:|--------:|--------:|--------:|----------:|
| **UnstashBatch** | **8**        |     **2.966 μs** |   **0.4848 μs** |   **0.1729 μs** |  **0.1242** |       **-** |       **-** |   **1.14 KB** |
| **UnstashBatch** | **1024**     |   **115.577 μs** |  **24.2513 μs** |  **10.7677 μs** |  **8.9286** |  **1.3736** |       **-** |  **72.64 KB** |
| **UnstashBatch** | **8192**     | **1,005.599 μs** | **401.1831 μs** | **143.0658 μs** | **75.0000** | **37.5000** | **37.5000** | **576.84 KB** |
