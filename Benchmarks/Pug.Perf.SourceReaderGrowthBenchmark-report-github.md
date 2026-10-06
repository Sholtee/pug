```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33438/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4


```
| Method                    | SourceLength | Mean         | Error       | StdDev      | Median       | Gen0     | Gen1     | Gen2     | Allocated |
|-------------------------- |------------- |-------------:|------------:|------------:|-------------:|---------:|---------:|---------:|----------:|
| **ReadUntilMissingDelimiter** | **4095**         |     **442.2 ns** |    **14.47 ns** |    **39.37 ns** |     **435.3 ns** |   **0.4959** |        **-** |        **-** |   **8.12 KB** |
| **ReadUntilMissingDelimiter** | **4096**         |     **954.0 ns** |    **22.93 ns** |    **63.92 ns** |     **931.8 ns** |   **1.4744** |   **0.1049** |        **-** |  **24.14 KB** |
| **ReadUntilMissingDelimiter** | **4097**         |     **965.7 ns** |    **40.43 ns** |   **114.04 ns** |     **924.5 ns** |   **1.4744** |   **0.1049** |        **-** |  **24.14 KB** |
| **ReadUntilMissingDelimiter** | **65536**        | **136,783.5 ns** | **1,631.18 ns** | **3,440.72 ns** | **135,686.6 ns** | **124.7559** | **124.7559** | **124.7559** | **504.28 KB** |
