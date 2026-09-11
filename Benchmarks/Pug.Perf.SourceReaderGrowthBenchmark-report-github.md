```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33296/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3


```
| Method                    | SourceLength | Mean         | Error       | StdDev      | Median       | Gen0     | Gen1     | Gen2     | Allocated |
|-------------------------- |------------- |-------------:|------------:|------------:|-------------:|---------:|---------:|---------:|----------:|
| **ReadUntilMissingDelimiter** | **4095**         |     **550.1 ns** |    **26.95 ns** |    **74.67 ns** |     **517.2 ns** |   **0.4959** |        **-** |        **-** |   **8.12 KB** |
| **ReadUntilMissingDelimiter** | **4096**         |   **1,217.4 ns** |    **24.28 ns** |    **59.56 ns** |   **1,213.3 ns** |   **1.4744** |   **0.1049** |        **-** |  **24.14 KB** |
| **ReadUntilMissingDelimiter** | **4097**         |   **1,298.0 ns** |    **44.72 ns** |   **117.02 ns** |   **1,274.1 ns** |   **1.4744** |   **0.1049** |        **-** |  **24.14 KB** |
| **ReadUntilMissingDelimiter** | **65536**        | **174,307.8 ns** | **1,959.62 ns** | **1,737.15 ns** | **174,306.3 ns** | **124.7559** | **124.7559** | **124.7559** | **504.28 KB** |
