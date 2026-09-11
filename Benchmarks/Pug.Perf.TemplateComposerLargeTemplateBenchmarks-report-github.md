```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33296/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]   : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3
  ShortRun : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method        | Included | Mean     | Error     | StdDev   | Gen0     | Gen1     | Gen2     | Allocated |
|-------------- |--------- |---------:|----------:|---------:|---------:|---------:|---------:|----------:|
| **ReadAllTokens** | **False**    | **24.91 ms** |  **5.208 ms** | **0.285 ms** | **625.0000** | **593.7500** | **281.2500** |   **6.97 MB** |
| **ReadAllTokens** | **True**     | **26.36 ms** | **28.009 ms** | **1.535 ms** | **625.0000** | **593.7500** | **281.2500** |   **6.98 MB** |
