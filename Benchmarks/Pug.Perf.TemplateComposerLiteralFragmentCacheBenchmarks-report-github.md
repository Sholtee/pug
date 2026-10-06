```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33438/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4
  Job-YLPXKJ : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4

IterationCount=3  WarmupCount=3  

```
| Method    | Transitive | Mean      | Error     | StdDev    | Ratio | Gen0   | Gen1   | Allocated | Alloc Ratio |
|---------- |----------- |----------:|----------:|----------:|------:|-------:|-------:|----------:|------------:|
| **ColdCache** | **False**      | **31.453 μs** | **1.6575 μs** | **0.0909 μs** |  **1.00** | **2.9297** | **0.1831** |  **47.98 KB** |        **1.00** |
| WarmCache | False      |  5.352 μs | 0.9039 μs | 0.0495 μs |  0.17 | 0.7095 | 0.0229 |  11.63 KB |        0.24 |
|           |            |           |           |           |       |        |        |           |             |
| **ColdCache** | **True**       | **35.077 μs** | **3.2100 μs** | **0.1760 μs** |  **1.00** | **3.5400** | **0.3052** |  **58.38 KB** |        **1.00** |
| WarmCache | True       |  5.810 μs | 0.5469 μs | 0.0300 μs |  0.17 | 0.7248 |      - |  11.92 KB |        0.20 |
