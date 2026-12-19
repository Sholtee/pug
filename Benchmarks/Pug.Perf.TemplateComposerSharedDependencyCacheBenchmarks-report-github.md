```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]   : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  ShortRun : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

Job=ShortRun  PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method           | TemplateCount | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0    | Gen1   | Allocated  | Alloc Ratio |
|----------------- |-------------- |----------:|----------:|----------:|------:|--------:|--------:|-------:|-----------:|------------:|
| **PerTemplateCache** | **4**             | **151.50 μs** |  **67.05 μs** |  **3.675 μs** |  **1.00** |    **0.03** | **21.9727** | **1.2207** |  **359.53 KB** |        **1.00** |
| SharedCache      | 4             |  94.58 μs |  39.24 μs |  2.151 μs |  0.62 |    0.02 | 10.8643 | 0.4883 |  178.97 KB |        0.50 |
|                  |               |           |           |           |       |         |         |        |            |             |
| **PerTemplateCache** | **16**            | **566.25 μs** | **284.46 μs** | **15.592 μs** |  **1.00** |    **0.03** | **87.8906** | **4.8828** | **1438.13 KB** |        **1.00** |
| SharedCache      | 16            | 297.93 μs |  76.21 μs |  4.177 μs |  0.53 |    0.01 | 32.7148 | 1.4648 |  535.31 KB |        0.37 |
