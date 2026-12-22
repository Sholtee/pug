```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  Job-YIJHXA : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  

```
| Method                     | SourceLength | Mean      | Error    | StdDev   | Gen0   | Allocated |
|--------------------------- |------------- |----------:|---------:|---------:|-------:|----------:|
| **ConsumeOneCharacterAtATime** | **4095**         |  **17.54 μs** | **0.266 μs** | **0.235 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **4096**         |  **17.36 μs** | **0.097 μs** | **0.086 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **4097**         |  **17.40 μs** | **0.130 μs** | **0.122 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **65536**        | **284.53 μs** | **5.332 μs** | **5.237 μs** | **0.4883** |   **8.12 KB** |
