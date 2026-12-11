```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.2 (25C56) [Darwin 25.2.0]
Unknown processor
.NET SDK 10.0.403
  [Host] : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  IterationCount=3  IterationTime=100ms
WarmupCount=2

```
| Method          | Keys  | Mean     | Error    | StdDev   | Gen0   | Allocated |
|---------------- |------ |---------:|---------:|---------:|-------:|----------:|
| **IdleGossipCycle** | **0**     | **501.7 ns** | **164.5 ns** |  **9.02 ns** | **0.1446** |   **1.21 KB** |
| **IdleGossipCycle** | **100**   | **508.3 ns** | **278.9 ns** | **15.29 ns** | **0.1466** |   **1.21 KB** |
| **IdleGossipCycle** | **10000** | **546.1 ns** | **585.5 ns** | **32.09 ns** | **0.1471** |   **1.21 KB** |
