```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  Job-YIJHXA : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  

```
| Method   | Input      | Mean        | Error     | StdDev      | Gen0      | Gen1     | Gen2   | Allocated   |
|--------- |----------- |------------:|----------:|------------:|----------:|---------:|-------:|------------:|
| **TryParse** | **Large.pug**  | **35,731.7 μs** | **945.81 μs** | **2,728.87 μs** | **1000.0000** | **333.3333** |      **-** | **20101.58 KB** |
| **TryParse** | **Medium.pug** |  **4,280.5 μs** |  **75.20 μs** |    **89.52 μs** |  **156.2500** |  **39.0625** | **7.8125** |  **2523.27 KB** |
| **TryParse** | **Small.pug**  |    **276.6 μs** |   **5.51 μs** |    **13.61 μs** |   **10.7422** |   **1.9531** |      **-** |   **177.47 KB** |
