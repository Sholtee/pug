```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.32995/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.302
  [Host]     : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3


```
| Method                     | SourceLength | Mean      | Error    | StdDev   | Median    | Gen0   | Allocated |
|--------------------------- |------------- |----------:|---------:|---------:|----------:|-------:|----------:|
| **ConsumeOneCharacterAtATime** | **4095**         |  **21.35 μs** | **0.211 μs** | **0.176 μs** |  **21.29 μs** | **0.4883** |   **8.11 KB** |
| **ConsumeOneCharacterAtATime** | **4096**         |  **20.30 μs** | **0.399 μs** | **0.720 μs** |  **19.91 μs** | **0.4883** |   **8.11 KB** |
| **ConsumeOneCharacterAtATime** | **4097**         |  **19.86 μs** | **0.091 μs** | **0.071 μs** |  **19.83 μs** | **0.4883** |   **8.11 KB** |
| **ConsumeOneCharacterAtATime** | **65536**        | **314.99 μs** | **6.267 μs** | **8.366 μs** | **310.38 μs** | **0.4883** |   **8.11 KB** |
