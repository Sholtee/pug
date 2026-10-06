```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33438/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]   : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4
  ShortRun : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method           | TemplateCount | Mean     | Error     | StdDev  | Ratio | Gen0    | Gen1   | Allocated  | Alloc Ratio |
|----------------- |-------------- |---------:|----------:|--------:|------:|--------:|-------:|-----------:|------------:|
| **PerTemplateCache** | **4**             | **225.7 μs** |  **32.96 μs** | **1.81 μs** |  **1.00** | **17.5781** | **0.9766** |  **293.66 KB** |        **1.00** |
| SharedCache      | 4             | 134.2 μs |  55.79 μs | 3.06 μs |  0.59 |  8.3008 | 0.4883 |  135.59 KB |        0.46 |
|                  |               |          |           |         |       |         |        |            |             |
| **PerTemplateCache** | **16**            | **902.8 μs** | **108.47 μs** | **5.95 μs** |  **1.00** | **70.3125** | **3.9063** | **1174.63 KB** |        **1.00** |
| SharedCache      | 16            | 431.5 μs | 100.64 μs | 5.52 μs |  0.48 | 23.4375 | 0.9766 |  383.94 KB |        0.33 |
