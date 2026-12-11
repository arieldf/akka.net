```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.2 (25C56) [Darwin 25.2.0]
Unknown processor
.NET SDK 10.0.403
  [Host] : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  IterationCount=3  IterationTime=100ms
WarmupCount=2

```
| Method       | Messages | Mean        | Error       | StdDev     | Median      | Gen0     | Gen1     | Gen2    | Allocated |
|------------- |--------- |------------:|------------:|-----------:|------------:|---------:|---------:|--------:|----------:|
| **UnstashBatch** | **8**        |    **13.80 μs** |   **167.81 μs** |   **9.199 μs** |    **10.15 μs** |   **0.1240** |        **-** |       **-** |   **1.41 KB** |
| **UnstashBatch** | **1024**     |   **155.36 μs** |   **969.50 μs** |  **53.141 μs** |   **129.05 μs** |   **9.2593** |        **-** |       **-** |  **88.79 KB** |
| **UnstashBatch** | **8192**     | **1,465.80 μs** | **2,391.99 μs** | **131.113 μs** | **1,462.77 μs** | **375.0000** | **375.0000** | **62.5000** | **705.29 KB** |
