```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]   : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  ShortRun : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

Job=ShortRun  PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method                    | SourceLength | Mean      | Error     | StdDev   | Gen0    | Gen1    | Gen2    | Allocated |
|-------------------------- |------------- |----------:|----------:|---------:|--------:|--------:|--------:|----------:|
| **ConsumeWithFixedLookahead** | **4095**         |  **18.61 μs** |  **1.377 μs** | **0.075 μs** |  **0.4883** |       **-** |       **-** |   **8.12 KB** |
| ConsumeAfterEndOfSource   | 4095         |  14.77 μs |  0.561 μs | 0.031 μs |  0.4883 |       - |       - |   8.12 KB |
| **ConsumeWithFixedLookahead** | **65535**        | **305.62 μs** | **12.115 μs** | **0.664 μs** |  **1.4648** |       **-** |       **-** |  **24.14 KB** |
| ConsumeAfterEndOfSource   | 65535        | 332.36 μs | 43.196 μs | 2.368 μs | 41.5039 | 41.5039 | 41.5039 | 248.22 KB |
