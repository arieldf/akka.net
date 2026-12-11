```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.2 (25C56) [Darwin 25.2.0]
Unknown processor
.NET SDK 10.0.403
  [Host] : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  IterationCount=7  IterationTime=150ms
WarmupCount=3

```
| Method       | GroupSize | Mean        | Error      | StdDev     | Req/sec   | Gen0     | Gen1     | Gen2     | Allocated |
|------------- |---------- |------------:|-----------:|-----------:|----------:|---------:|---------:|---------:|----------:|
| **PartialGroup** | **128**       |   **147.02 μs** |  **40.501 μs** |  **14.443 μs** |  **6 801,92** |   **2.8818** |        **-** |        **-** |  **28.37 KB** |
| FullGroup    | 128       |    56.61 μs |   3.551 μs |   1.577 μs | 17 663,45 |   4.1168 |        - |        - |  33.83 KB |
| **PartialGroup** | **100000**    |   **577.68 μs** |  **30.941 μs** |  **13.738 μs** |  **1 731,05** | **628.9063** | **628.9063** | **179.6875** | **811.62 KB** |
| FullGroup    | 100000    | 4,980.54 μs | 946.190 μs | 420.114 μs |    200,78 | 625.0000 | 625.0000 | 156.2500 | 844.05 KB |
