```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33296/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]   : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3
  ShortRun : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method              | Depth | Mean     | Error     | StdDev    | Gen0   | Gen1   | Allocated |
|-------------------- |------ |---------:|----------:|----------:|-------:|-------:|----------:|
| **ComposeNestedBlocks** | **1**     | **1.499 μs** | **0.3520 μs** | **0.0193 μs** | **0.1926** |      **-** |   **3.17 KB** |
| **ComposeNestedBlocks** | **8**     | **3.573 μs** | **0.9248 μs** | **0.0507 μs** | **0.4044** | **0.0038** |   **6.64 KB** |
