```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  Job-YIJHXA : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  

```
| Method         | Expression           | Mean      | Error     | StdDev    | Gen0   | Gen1   | Gen2   | Allocated |
|--------------- |--------------------- |----------:|----------:|----------:|-------:|-------:|-------:|----------:|
| **ReadExpression** | **model.IsVisible**      |  **5.363 μs** | **0.1055 μs** | **0.1578 μs** | **0.2518** | **0.0610** | **0.0153** |   **3.88 KB** |
| **ReadExpression** | **model(...)ible) [61]** | **10.095 μs** | **0.2001 μs** | **0.4638 μs** | **0.3662** | **0.1221** | **0.0305** |    **5.7 KB** |
