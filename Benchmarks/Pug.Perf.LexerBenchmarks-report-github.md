```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33296/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3


```
| Method   | Input      | Mean        | Error     | StdDev      | Gen0      | Gen1     | Gen2   | Allocated   |
|--------- |----------- |------------:|----------:|------------:|----------:|---------:|-------:|------------:|
| **Tokenize** | **Large.pug**  | **38,727.6 μs** | **886.12 μs** | **2,440.63 μs** | **1000.0000** | **500.0000** |      **-** | **17766.95 KB** |
| **Tokenize** | **Medium.pug** |  **5,243.8 μs** | **154.30 μs** |   **440.24 μs** |  **140.6250** |  **39.0625** | **7.8125** |  **2231.74 KB** |
| **Tokenize** | **Small.pug**  |    **310.7 μs** |   **6.18 μs** |    **16.40 μs** |    **8.7891** |   **1.9531** |      **-** |    **152.6 KB** |
