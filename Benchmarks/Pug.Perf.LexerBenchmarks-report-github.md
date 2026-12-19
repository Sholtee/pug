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
| **Tokenize** | **Large.pug**  | **28,365.9 μs** | **696.37 μs** | **1,986.77 μs** | **1000.0000** | **333.3333** |      **-** | **17646.52 KB** |
| **Tokenize** | **Medium.pug** |  **3,757.6 μs** |  **73.06 μs** |    **75.02 μs** |  **140.6250** |  **39.0625** | **7.8125** |   **2218.1 KB** |
| **Tokenize** | **Small.pug**  |    **238.0 μs** |   **4.73 μs** |    **10.48 μs** |    **8.7891** |   **1.9531** |      **-** |   **151.14 KB** |
