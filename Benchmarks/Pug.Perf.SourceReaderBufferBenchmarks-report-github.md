```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33296/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]   : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3
  ShortRun : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method                    | SourceLength | Mean      | Error      | StdDev   | Gen0    | Gen1    | Gen2    | Allocated |
|-------------------------- |------------- |----------:|-----------:|---------:|--------:|--------:|--------:|----------:|
| **ConsumeWithFixedLookahead** | **4095**         |  **56.68 μs** |   **3.423 μs** | **0.188 μs** |  **0.4883** |       **-** |       **-** |   **8.12 KB** |
| ConsumeAfterEndOfSource   | 4095         |  31.63 μs |   1.762 μs | 0.097 μs |  0.4883 |       - |       - |   8.12 KB |
| **ConsumeWithFixedLookahead** | **65535**        | **677.74 μs** | **114.865 μs** | **6.296 μs** |  **0.9766** |       **-** |       **-** |  **24.14 KB** |
| ConsumeAfterEndOfSource   | 65535        | 638.86 μs |  82.330 μs | 4.513 μs | 41.0156 | 41.0156 | 41.0156 | 248.22 KB |
