```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]   : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  ShortRun : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

Job=ShortRun  PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method           | TemplateCount | Mean     | Error    | StdDev  | Ratio | Gen0    | Gen1   | Allocated  | Alloc Ratio |
|----------------- |-------------- |---------:|---------:|--------:|------:|--------:|-------:|-----------:|------------:|
| **PerTemplateCache** | **4**             | **167.0 μs** | **17.55 μs** | **0.96 μs** |  **1.00** | **21.9727** | **1.4648** |  **360.16 KB** |        **1.00** |
| SharedCache      | 4             | 106.3 μs |  8.20 μs | 0.45 μs |  0.64 | 10.8643 | 0.6104 |  179.15 KB |        0.50 |
|                  |               |          |          |         |       |         |        |            |             |
| **PerTemplateCache** | **16**            | **673.4 μs** | **90.00 μs** | **4.93 μs** |  **1.00** | **87.8906** | **5.8594** | **1440.63 KB** |        **1.00** |
| SharedCache      | 16            | 365.4 μs | 62.82 μs | 3.44 μs |  0.54 | 32.7148 | 2.4414 |  535.59 KB |        0.37 |
