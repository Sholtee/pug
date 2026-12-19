```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]   : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  ShortRun : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

Job=ShortRun  PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method            | IncludeCount | Mean       | Error     | StdDev    | Ratio | RatioSD | Gen0    | Gen1   | Allocated | Alloc Ratio |
|------------------ |------------- |-----------:|----------:|----------:|------:|--------:|--------:|-------:|----------:|------------:|
| **PlainTemplate**     | **1**            |   **4.351 μs** |  **2.435 μs** | **0.1335 μs** |  **1.00** |    **0.04** |  **0.8545** | **0.0305** |  **14.04 KB** |        **1.00** |
| InheritedTemplate | 1            |   6.768 μs |  1.202 μs | 0.0659 μs |  1.56 |    0.04 |  1.0529 | 0.0076 |  17.27 KB |        1.23 |
|                   |              |            |           |           |       |         |         |        |           |             |
| **PlainTemplate**     | **32**           | **103.668 μs** | **23.396 μs** | **1.2824 μs** |  **1.00** |    **0.02** | **10.0098** | **0.4883** | **163.51 KB** |        **1.00** |
| InheritedTemplate | 32           | 119.703 μs | 56.649 μs | 3.1051 μs |  1.15 |    0.03 | 10.9863 | 0.6104 | 179.45 KB |        1.10 |
