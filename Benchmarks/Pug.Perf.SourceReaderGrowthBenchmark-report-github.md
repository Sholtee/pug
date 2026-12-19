```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  Job-YIJHXA : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  

```
| Method                    | SourceLength | Mean         | Error       | StdDev      | Gen0     | Gen1     | Gen2     | Allocated |
|-------------------------- |------------- |-------------:|------------:|------------:|---------:|---------:|---------:|----------:|
| **ReadUntilMissingDelimiter** | **4095**         |     **384.7 ns** |     **9.50 ns** |    **26.48 ns** |   **0.4959** |        **-** |        **-** |   **8.12 KB** |
| **ReadUntilMissingDelimiter** | **4096**         |     **856.3 ns** |    **17.00 ns** |    **31.52 ns** |   **1.4753** |   **0.1049** |        **-** |  **24.14 KB** |
| **ReadUntilMissingDelimiter** | **4097**         |     **893.7 ns** |    **17.88 ns** |    **47.10 ns** |   **1.4753** |   **0.1049** |        **-** |  **24.14 KB** |
| **ReadUntilMissingDelimiter** | **65536**        | **136,218.3 ns** | **1,155.81 ns** | **1,024.60 ns** | **124.7559** | **124.7559** | **124.7559** | **504.28 KB** |
