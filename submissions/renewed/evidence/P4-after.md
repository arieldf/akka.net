```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.2 (25C56) [Darwin 25.2.0]
Unknown processor
.NET SDK 10.0.403
  [Host] : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  IterationCount=7  IterationTime=150ms
WarmupCount=3

```
| Method       | GroupSize | Mean        | Error     | StdDev   | Median      | Req/sec   | Gen0     | Gen1     | Gen2    | Allocated |
|------------- |---------- |------------:|----------:|---------:|------------:|----------:|---------:|---------:|--------:|----------:|
| **PartialGroup** | **128**       |   **141.42 μs** |  **50.21 μs** | **22.29 μs** |   **136.83 μs** |  **7 071,37** |   **3.3708** |        **-** |       **-** |  **27.82 KB** |
| FullGroup    | 128       |    92.85 μs | 161.51 μs | 57.60 μs |    69.36 μs | 10 770,60 |   3.4091 |        - |       - |  33.28 KB |
| **PartialGroup** | **100000**    |   **338.06 μs** |  **47.71 μs** | **21.19 μs** |   **329.81 μs** |  **2 958,03** | **318.5484** | **318.5484** | **88.7097** | **419.19 KB** |
| FullGroup    | 100000    | 4,466.07 μs | 171.49 μs | 61.15 μs | 4,440.42 μs |    223,91 | 384.6154 | 384.6154 |       - | 451.06 KB |
