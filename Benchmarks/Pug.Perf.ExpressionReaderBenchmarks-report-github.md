```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33438/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v4


```
| Method         | Expression           | Mean      | Error     | StdDev    | Gen0   | Gen1   | Gen2   | Allocated |
|--------------- |--------------------- |----------:|----------:|----------:|-------:|-------:|-------:|----------:|
| **ReadExpression** | **model.IsVisible**      |  **7.071 μs** | **0.2659 μs** | **0.7714 μs** | **0.2518** | **0.0839** | **0.0229** |    **3.8 KB** |
| **ReadExpression** | **model(...)ible) [61]** | **13.663 μs** | **0.2680 μs** | **0.3087 μs** | **0.3357** | **0.0916** |      **-** |   **5.75 KB** |
