```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33438/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]   : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4
  ShortRun : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method              | SourceLength | Mean          | Error        | StdDev       | Ratio | RatioSD | Gen0     | Gen1     | Gen2     | Allocated | Alloc Ratio |
|-------------------- |------------- |--------------:|-------------:|-------------:|------:|--------:|---------:|---------:|---------:|----------:|------------:|
| **ReadUntilAndConsume** | **4096**         |   **1,417.31 ns** |  **2,397.86 ns** |   **131.435 ns** |  **1.01** |    **0.12** |   **1.9684** |   **0.1221** |        **-** |   **32936 B** |       **1.000** |
| ReadToEnd           | 4096         |      92.23 ns |    222.97 ns |    12.222 ns |  0.07 |    0.01 |   0.0057 |        - |        - |      96 B |       0.003 |
|                     |              |               |              |              |       |         |          |          |          |           |             |
| **ReadUntilAndConsume** | **65536**        | **228,519.94 ns** | **46,433.25 ns** | **2,545.163 ns** | **1.000** |    **0.01** | **166.5039** | **166.5039** | **166.5039** |  **647488 B** |       **1.000** |
| ReadToEnd           | 65536        |   1,324.00 ns |    102.61 ns |     5.624 ns | 0.006 |    0.00 |   0.0057 |        - |        - |      96 B |       0.000 |
