```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.2 (25C56) [Darwin 25.2.0]
Unknown processor
.NET SDK 10.0.403
  [Host] : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  IterationCount=3  IterationTime=100ms
WarmupCount=2

```
| Method       | Messages | Mean         | Error          | StdDev        | Median       | Gen0    | Gen1    | Gen2    | Allocated |
|------------- |--------- |-------------:|---------------:|--------------:|-------------:|--------:|--------:|--------:|----------:|
| **UnstashBatch** | **8**        |     **2.572 μs** |      **0.6062 μs** |     **0.0332 μs** |     **2.558 μs** |  **0.1215** |       **-** |       **-** |   **1.14 KB** |
| **UnstashBatch** | **1024**     |    **86.791 μs** |     **12.8049 μs** |     **0.7019 μs** |    **86.817 μs** |  **9.2905** |  **1.6892** |       **-** |  **72.64 KB** |
| **UnstashBatch** | **8192**     | **2,482.209 μs** | **23,920.9848 μs** | **1,311.1899 μs** | **1,877.774 μs** | **78.1250** | **39.0625** | **39.0625** | **576.85 KB** |
