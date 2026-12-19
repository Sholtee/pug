```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  Job-YIJHXA : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  

```
| Method                     | SourceLength | Mean      | Error    | StdDev   | Gen0   | Allocated |
|--------------------------- |------------- |----------:|---------:|---------:|-------:|----------:|
| **ConsumeOneCharacterAtATime** | **4095**         |  **15.93 μs** | **0.087 μs** | **0.073 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **4096**         |  **15.95 μs** | **0.086 μs** | **0.067 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **4097**         |  **15.97 μs** | **0.101 μs** | **0.089 μs** | **0.4883** |   **8.12 KB** |
| **ConsumeOneCharacterAtATime** | **65536**        | **246.20 μs** | **3.097 μs** | **2.418 μs** | **0.4883** |   **8.12 KB** |
