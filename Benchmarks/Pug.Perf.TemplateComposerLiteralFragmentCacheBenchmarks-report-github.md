```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  Job-XKLIUR : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  WarmupCount=3  

```
| Method    | Transitive | Mean      | Error     | StdDev    | Ratio | Gen0   | Gen1   | Allocated | Alloc Ratio |
|---------- |----------- |----------:|----------:|----------:|------:|-------:|-------:|----------:|------------:|
| **ColdCache** | **False**      | **36.032 μs** | **4.5181 μs** | **0.2477 μs** |  **1.00** | **3.3569** | **0.1831** |  **55.49 KB** |        **1.00** |
| WarmCache | False      |  6.689 μs | 1.3561 μs | 0.0743 μs |  0.19 | 0.9842 | 0.0381 |  16.14 KB |        0.29 |
|           |            |           |           |           |       |        |        |           |             |
| **ColdCache** | **True**       | **40.888 μs** | **3.3060 μs** | **0.1812 μs** |  **1.00** | **4.1504** | **0.3662** |  **68.66 KB** |        **1.00** |
| WarmCache | True       |  7.112 μs | 0.5763 μs | 0.0316 μs |  0.17 | 0.9995 | 0.0076 |  16.44 KB |        0.24 |
