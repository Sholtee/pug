```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  Job-YIJHXA : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  

```
| Method                    | SourceLength | Mean         | Error       | StdDev      | Gen0     | Gen1     | Gen2     | Allocated |
|-------------------------- |------------- |-------------:|------------:|------------:|---------:|---------:|---------:|----------:|
| **ReadUntilMissingDelimiter** | **4095**         |     **465.2 ns** |     **5.15 ns** |     **4.82 ns** |   **0.4964** |        **-** |        **-** |   **8.12 KB** |
| **ReadUntilMissingDelimiter** | **4096**         |   **1,016.6 ns** |    **20.00 ns** |    **37.06 ns** |   **1.4744** |   **0.1049** |        **-** |  **24.14 KB** |
| **ReadUntilMissingDelimiter** | **4097**         |   **1,034.5 ns** |    **19.67 ns** |    **19.32 ns** |   **1.4744** |   **0.1049** |        **-** |  **24.14 KB** |
| **ReadUntilMissingDelimiter** | **65536**        | **148,677.4 ns** | **2,464.60 ns** | **2,305.39 ns** | **124.7559** | **124.7559** | **124.7559** | **504.28 KB** |
