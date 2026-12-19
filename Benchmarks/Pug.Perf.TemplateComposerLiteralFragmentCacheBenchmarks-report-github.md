```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  Job-XKLIUR : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  WarmupCount=3  

```
| Method    | Transitive | Mean      | Error    | StdDev    | Ratio | Gen0   | Gen1   | Allocated | Alloc Ratio |
|---------- |----------- |----------:|---------:|----------:|------:|-------:|-------:|----------:|------------:|
| **ColdCache** | **False**      | **31.964 μs** | **4.168 μs** | **0.2285 μs** |  **1.00** | **3.3569** | **0.2441** |  **55.33 KB** |        **1.00** |
| WarmCache | False      |  5.653 μs | 2.461 μs | 0.1349 μs |  0.18 | 0.9842 | 0.0381 |  16.14 KB |        0.29 |
|           |            |           |          |           |       |        |        |           |             |
| **ColdCache** | **True**       | **35.270 μs** | **3.373 μs** | **0.1849 μs** |  **1.00** | **4.1504** | **0.3662** |   **68.5 KB** |        **1.00** |
| WarmCache | True       |  6.011 μs | 2.829 μs | 0.1551 μs |  0.17 | 0.9995 | 0.0076 |  16.44 KB |        0.24 |
