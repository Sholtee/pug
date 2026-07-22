```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.32995/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.302
  [Host]     : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3


```
| Method   | Input      | Mean        | Error     | StdDev      | Gen0     | Gen1     | Gen2   | Allocated   |
|--------- |----------- |------------:|----------:|------------:|---------:|---------:|-------:|------------:|
| **Tokenize** | **Large.pug**  | **30,806.0 μs** | **611.80 μs** | **1,087.48 μs** | **937.5000** | **187.5000** |      **-** | **15334.34 KB** |
| **Tokenize** | **Medium.pug** |  **3,959.6 μs** |  **78.71 μs** |    **73.62 μs** | **125.0000** |  **31.2500** | **7.8125** |  **1928.02 KB** |
| **Tokenize** | **Small.pug**  |    **249.1 μs** |   **4.32 μs** |     **5.14 μs** |   **7.8125** |   **1.4648** |      **-** |   **132.14 KB** |
