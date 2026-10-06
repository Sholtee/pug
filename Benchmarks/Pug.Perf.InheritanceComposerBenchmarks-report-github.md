```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33438/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]   : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4
  ShortRun : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method              | Depth | Mean      | Error     | StdDev    | Gen0   | Gen1   | Allocated |
|-------------------- |------ |----------:|----------:|----------:|-------:|-------:|----------:|
| **ComposeNestedBlocks** | **1**     |  **1.600 μs** | **0.1590 μs** | **0.0087 μs** | **0.1793** |      **-** |   **2.94 KB** |
| **ComposeNestedBlocks** | **8**     |  **3.802 μs** | **0.5502 μs** | **0.0302 μs** | **0.3662** | **0.0038** |   **6.02 KB** |
| **ComposeNestedBlocks** | **32**    | **11.519 μs** | **1.8856 μs** | **0.1034 μs** | **0.9918** | **0.0305** |  **16.32 KB** |
