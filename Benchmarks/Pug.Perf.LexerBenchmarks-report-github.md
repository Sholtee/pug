```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.34034/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  Job-YIJHXA : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3

PowerPlanMode=67b4a053-3646-4532-affd-0535c9ea82a7  

```
| Method   | Input      | Mean        | Error     | StdDev      | Gen0      | Gen1     | Gen2   | Allocated  |
|--------- |----------- |------------:|----------:|------------:|----------:|---------:|-------:|-----------:|
| **Tokenize** | **Large.pug**  | **43,071.7 μs** | **830.61 μs** | **2,356.32 μs** | **1076.9231** | **230.7692** |      **-** | **17753.3 KB** |
| **Tokenize** | **Medium.pug** |  **5,410.6 μs** | **108.19 μs** |    **95.91 μs** |  **140.6250** |  **39.0625** | **7.8125** | **2231.62 KB** |
| **Tokenize** | **Small.pug**  |    **317.0 μs** |   **6.33 μs** |     **5.92 μs** |    **8.7891** |   **1.9531** |      **-** |  **152.34 KB** |
