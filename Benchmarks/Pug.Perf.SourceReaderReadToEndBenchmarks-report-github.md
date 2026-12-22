```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]   : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  ShortRun : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

Job=ShortRun  PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method              | SourceLength | Mean         | Error        | StdDev      | Ratio | RatioSD | Gen0     | Gen1     | Gen2     | Allocated | Alloc Ratio |
|-------------------- |------------- |-------------:|-------------:|------------:|------:|--------:|---------:|---------:|---------:|----------:|------------:|
| **ReadUntilAndConsume** | **4096**         |   **1,433.6 ns** |    **329.28 ns** |    **18.05 ns** |  **1.00** |    **0.02** |   **1.9684** |   **0.1221** |        **-** |   **32936 B** |       **1.000** |
| ReadToEnd           | 4096         |     107.2 ns |     22.75 ns |     1.25 ns |  0.07 |    0.00 |   0.0057 |        - |        - |      96 B |       0.003 |
|                     |              |              |              |             |       |         |          |          |          |           |             |
| **ReadUntilAndConsume** | **65536**        | **209,471.8 ns** | **41,504.86 ns** | **2,275.02 ns** | **1.000** |    **0.01** | **166.5039** | **166.5039** | **166.5039** |  **647488 B** |       **1.000** |
| ReadToEnd           | 65536        |   1,538.1 ns |     73.56 ns |     4.03 ns | 0.007 |    0.00 |   0.0057 |        - |        - |      96 B |       0.000 |
