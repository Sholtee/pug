```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  Job-YIJHXA : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  

```
| Method         | Expression           | Mean      | Error     | StdDev    | Gen0   | Gen1   | Gen2   | Allocated |
|--------------- |--------------------- |----------:|----------:|----------:|-------:|-------:|-------:|----------:|
| **ReadExpression** | **model.IsVisible**      |  **5.256 μs** | **0.0756 μs** | **0.0707 μs** | **0.2518** | **0.0610** | **0.0153** |   **3.97 KB** |
| **ReadExpression** | **model(...)ible) [61]** | **11.276 μs** | **0.1601 μs** | **0.1498 μs** | **0.3815** | **0.1221** | **0.0305** |   **5.78 KB** |
