```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.2 (25C56) [Darwin 25.2.0]
Unknown processor
.NET SDK 10.0.403
  [Host] : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  IterationCount=4  IterationTime=150ms
WarmupCount=2

```
| Method             | Gaps | Mean        | Error        | StdDev      | Gen0   | Allocated |
|------------------- |----- |------------:|-------------:|------------:|-------:|----------:|
| **ExtractDeliverable** | **0**    |    **277.4 ns** |    **138.83 ns** |     **7.61 ns** | **0.0408** |     **352 B** |
| **ExtractDeliverable** | **8**    |    **749.4 ns** |     **34.85 ns** |     **1.91 ns** | **0.0957** |     **832 B** |
| **ExtractDeliverable** | **128**  | **30,066.8 ns** | **34,073.03 ns** | **5,272.84 ns** | **0.7508** |    **6785 B** |
