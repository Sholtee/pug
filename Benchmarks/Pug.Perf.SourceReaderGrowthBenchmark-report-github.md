```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33158/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.400
  [Host]     : .NET 10.0.11 (10.0.11, 10.0.1126.37416), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.11 (10.0.11, 10.0.1126.37416), X64 RyuJIT x86-64-v3


```
| Method                    | SourceLength | Mean         | Error       | StdDev      | Gen0     | Gen1     | Gen2     | Allocated |
|-------------------------- |------------- |-------------:|------------:|------------:|---------:|---------:|---------:|----------:|
| **ReadUntilMissingDelimiter** | **4095**         |     **507.0 ns** |     **8.80 ns** |     **7.80 ns** |   **0.4959** |        **-** |        **-** |   **8.12 KB** |
| **ReadUntilMissingDelimiter** | **4096**         |   **1,222.2 ns** |    **24.25 ns** |    **50.62 ns** |   **1.4744** |   **0.1049** |        **-** |  **24.14 KB** |
| **ReadUntilMissingDelimiter** | **4097**         |   **1,548.3 ns** |    **71.88 ns** |   **211.94 ns** |   **1.4744** |   **0.1049** |        **-** |  **24.14 KB** |
| **ReadUntilMissingDelimiter** | **65536**        | **193,140.8 ns** | **1,876.81 ns** | **1,755.57 ns** | **124.7559** | **124.7559** | **124.7559** | **504.28 KB** |
