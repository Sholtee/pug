```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]   : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  ShortRun : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

Job=ShortRun  PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method            | IncludeCount | Mean       | Error      | StdDev    | Ratio | RatioSD | Gen0    | Gen1   | Allocated | Alloc Ratio |
|------------------ |------------- |-----------:|-----------:|----------:|------:|--------:|--------:|-------:|----------:|------------:|
| **PlainTemplate**     | **1**            |   **5.022 μs** |  **0.4124 μs** | **0.0226 μs** |  **1.00** |    **0.01** |  **0.8545** | **0.0305** |  **14.04 KB** |        **1.00** |
| InheritedTemplate | 1            |   7.971 μs |  1.5465 μs | 0.0848 μs |  1.59 |    0.02 |  1.0529 | 0.0305 |  17.28 KB |        1.23 |
|                   |              |            |            |           |       |         |         |        |           |             |
| **PlainTemplate**     | **32**           | **129.062 μs** | **15.6192 μs** | **0.8561 μs** |  **1.00** |    **0.01** | **10.0098** | **0.4883** | **163.51 KB** |        **1.00** |
| InheritedTemplate | 32           | 143.043 μs |  8.9999 μs | 0.4933 μs |  1.11 |    0.01 | 10.9863 | 0.4883 | 179.46 KB |        1.10 |
