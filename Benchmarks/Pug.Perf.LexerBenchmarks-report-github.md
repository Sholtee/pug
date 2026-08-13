```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33158/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.400
  [Host]     : .NET 10.0.11 (10.0.11, 10.0.1126.37416), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.11 (10.0.11, 10.0.1126.37416), X64 RyuJIT x86-64-v3


```
| Method   | Input      | Mean        | Error     | StdDev      | Median      | Gen0     | Gen1    | Allocated   |
|--------- |----------- |------------:|----------:|------------:|------------:|---------:|--------:|------------:|
| **Tokenize** | **Large.pug**  | **33,205.1 μs** | **976.89 μs** | **2,771.27 μs** | **31,881.7 μs** | **500.0000** |       **-** | **16188.56 KB** |
| **Tokenize** | **Medium.pug** |  **4,865.0 μs** |  **96.44 μs** |   **163.76 μs** |  **4,831.4 μs** | **117.1875** | **23.4375** |  **2034.49 KB** |
| **Tokenize** | **Small.pug**  |    **310.8 μs** |   **6.19 μs** |     **8.47 μs** |    **310.7 μs** |   **7.8125** |  **1.9531** |   **139.02 KB** |
