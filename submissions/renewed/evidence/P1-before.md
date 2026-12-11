```

BenchmarkDotNet v0.15.8, macOS Tahoe 26.2 (25C56) [Darwin 25.2.0]
Unknown processor
.NET SDK 10.0.403
  [Host] : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v3

Toolchain=InProcessEmitToolchain  IterationCount=3  IterationTime=100ms
WarmupCount=2

```
| Method          | Keys  | Mean          | Error          | StdDev         | Gen0      | Allocated   |
|---------------- |------ |--------------:|---------------:|---------------:|----------:|------------:|
| **IdleGossipCycle** | **0**     |      **1.255 μs** |       **1.104 μs** |      **0.0605 μs** |    **0.1619** |     **1.37 KB** |
| **IdleGossipCycle** | **100**   |  **2,569.783 μs** |  **25,449.522 μs** |  **1,394.9742 μs** |   **20.8333** |   **312.59 KB** |
| **IdleGossipCycle** | **10000** | **99,027.791 μs** | **190,595.389 μs** | **10,447.1764 μs** | **3000.0000** | **31099.85 KB** |
