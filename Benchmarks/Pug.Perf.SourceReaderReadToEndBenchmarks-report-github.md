```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]   : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  ShortRun : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

Job=ShortRun  PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  IterationCount=3  
LaunchCount=1  WarmupCount=3  

```
| Method              | SourceLength | Mean          | Error       | StdDev     | Ratio | RatioSD | Gen0     | Gen1     | Gen2     | Allocated | Alloc Ratio |
|-------------------- |------------- |--------------:|------------:|-----------:|------:|--------:|---------:|---------:|---------:|----------:|------------:|
| **ReadUntilAndConsume** | **4096**         |   **1,413.07 ns** | **1,496.71 ns** |  **82.040 ns** |  **1.00** |    **0.07** |   **1.9684** |   **0.1221** |        **-** |   **32936 B** |       **1.000** |
| ReadToEnd           | 4096         |      84.52 ns |    17.10 ns |   0.937 ns |  0.06 |    0.00 |   0.0057 |        - |        - |      96 B |       0.003 |
|                     |              |               |             |            |       |         |          |          |          |           |             |
| **ReadUntilAndConsume** | **65536**        | **189,498.40 ns** | **2,909.48 ns** | **159.479 ns** | **1.000** |    **0.00** | **166.5039** | **166.5039** | **166.5039** |  **647488 B** |       **1.000** |
| ReadToEnd           | 65536        |   1,334.51 ns |   240.46 ns |  13.180 ns | 0.007 |    0.00 |   0.0057 |        - |        - |      96 B |       0.000 |
