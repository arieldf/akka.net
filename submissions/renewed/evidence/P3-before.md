```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.2 (25C56) [Darwin 25.2.0]
Unknown processor
.NET SDK 10.0.403
  [Host] : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  IterationCount=4  IterationTime=150ms
WarmupCount=2

```
| Method             | Gaps | Mean         | Error       | StdDev      | Gen0    | Allocated |
|------------------- |----- |-------------:|------------:|------------:|--------:|----------:|
| **ExtractDeliverable** | **0**    |     **670.4 ns** |  **1,716.1 ns** |   **265.58 ns** |  **0.0416** |     **352 B** |
| **ExtractDeliverable** | **8**    |   **3,962.7 ns** |    **959.8 ns** |    **52.61 ns** |  **0.8622** |    **7280 B** |
| **ExtractDeliverable** | **128**  | **456,447.9 ns** | **48,230.7 ns** | **7,463.76 ns** | **75.0000** |  **660045 B** |
