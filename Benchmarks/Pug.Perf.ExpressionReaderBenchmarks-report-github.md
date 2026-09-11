```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33296/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.401
  [Host]     : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.12 (10.0.12, 10.0.1226.42308), X64 RyuJIT x86-64-v3


```
| Method         | Expression           | Mean      | Error     | StdDev    | Gen0   | Gen1   | Gen2   | Allocated |
|--------------- |--------------------- |----------:|----------:|----------:|-------:|-------:|-------:|----------:|
| **ReadExpression** | **model.IsVisible**      |  **6.701 μs** | **0.1334 μs** | **0.1639 μs** | **0.2518** | **0.0839** | **0.0229** |    **3.8 KB** |
| **ReadExpression** | **model(...)ible) [61]** | **12.351 μs** | **0.2445 μs** | **0.5263 μs** | **0.3357** | **0.0916** |      **-** |   **5.75 KB** |
