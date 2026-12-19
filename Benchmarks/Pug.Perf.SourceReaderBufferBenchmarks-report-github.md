```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]   : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  ShortRun : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

Job=ShortRun  PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method                    | SourceLength | Mean      | Error     | StdDev   | Gen0    | Gen1    | Gen2    | Allocated |
|-------------------------- |------------- |----------:|----------:|---------:|--------:|--------:|--------:|----------:|
| **ConsumeWithFixedLookahead** | **4095**         |  **16.98 μs** |  **1.046 μs** | **0.057 μs** |  **0.4883** |       **-** |       **-** |   **8.12 KB** |
| ConsumeAfterEndOfSource   | 4095         |  12.59 μs |  5.425 μs | 0.297 μs |  0.4883 |       - |       - |   8.12 KB |
| **ConsumeWithFixedLookahead** | **65535**        | **258.87 μs** | **64.824 μs** | **3.553 μs** |  **1.4648** |       **-** |       **-** |  **24.14 KB** |
| ConsumeAfterEndOfSource   | 65535        | 251.83 μs |  8.914 μs | 0.489 μs | 41.5039 | 41.5039 | 41.5039 | 248.22 KB |
