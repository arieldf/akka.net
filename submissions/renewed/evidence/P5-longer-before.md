```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.2 (25C56) [Darwin 25.2.0]
Unknown processor
.NET SDK 10.0.403
  [Host] : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  IterationCount=8  IterationTime=150ms
WarmupCount=3

```
| Method       | Messages | Mean         | Error       | StdDev     | Gen0     | Gen1     | Gen2    | Allocated |
|------------- |--------- |-------------:|------------:|-----------:|---------:|---------:|--------:|----------:|
| **UnstashBatch** | **8**        |     **2.863 μs** |   **0.0846 μs** |  **0.0376 μs** |   **0.1666** |        **-** |       **-** |   **1.41 KB** |
| **UnstashBatch** | **1024**     |   **108.626 μs** |   **7.6162 μs** |  **3.3816 μs** |  **10.9012** |   **1.4535** |       **-** |  **88.78 KB** |
| **UnstashBatch** | **8192**     | **1,560.417 μs** | **131.0150 μs** | **58.1715 μs** | **375.0000** | **375.0000** | **62.5000** |  **705.3 KB** |
