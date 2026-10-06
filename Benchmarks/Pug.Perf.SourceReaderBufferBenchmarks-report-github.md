```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33438/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]   : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4
  ShortRun : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method                    | SourceLength | Mean      | Error      | StdDev    | Gen0    | Gen1    | Gen2    | Allocated |
|-------------------------- |------------- |----------:|-----------:|----------:|--------:|--------:|--------:|----------:|
| **ConsumeWithFixedLookahead** | **4095**         |  **43.95 μs** |   **1.017 μs** |  **0.056 μs** |  **0.4883** |       **-** |       **-** |   **8.12 KB** |
| ConsumeAfterEndOfSource   | 4095         |  23.91 μs |   3.955 μs |  0.217 μs |  0.4883 |       - |       - |   8.12 KB |
| **ConsumeWithFixedLookahead** | **65535**        | **316.75 μs** | **663.842 μs** | **36.387 μs** |  **0.9766** |       **-** |       **-** |  **24.14 KB** |
| ConsumeAfterEndOfSource   | 65535        | 273.50 μs |  20.858 μs |  1.143 μs | 41.5039 | 41.5039 | 41.5039 | 248.22 KB |
