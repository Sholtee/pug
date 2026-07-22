```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.32995/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.302
  [Host]     : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3


```
| Method                    | SourceLength | Mean         | Error       | StdDev       | Median       | Gen0     | Gen1     | Gen2     | Allocated |
|-------------------------- |------------- |-------------:|------------:|-------------:|-------------:|---------:|---------:|---------:|----------:|
| **ReadUntilMissingDelimiter** | **4095**         |     **521.2 ns** |    **12.98 ns** |     **37.86 ns** |     **513.6 ns** |   **0.4921** |        **-** |        **-** |   **8.05 KB** |
| **ReadUntilMissingDelimiter** | **4096**         |   **1,674.5 ns** |   **148.97 ns** |    **439.24 ns** |   **1,441.6 ns** |   **1.4725** |   **0.0458** |        **-** |  **24.08 KB** |
| **ReadUntilMissingDelimiter** | **4097**         |   **1,695.0 ns** |   **162.63 ns** |    **479.51 ns** |   **1,616.2 ns** |   **1.4725** |   **0.0458** |        **-** |  **24.08 KB** |
| **ReadUntilMissingDelimiter** | **65536**        | **180,006.8 ns** | **5,257.87 ns** | **15,502.96 ns** | **187,380.6 ns** | **124.7559** | **124.7559** | **124.7559** | **504.21 KB** |
