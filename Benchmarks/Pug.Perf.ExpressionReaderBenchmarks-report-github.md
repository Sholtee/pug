```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.32995/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 9V74 2.60GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.302
  [Host]     : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3


```
| Method         | Expression           | Mean      | Error     | StdDev    | Gen0   | Gen1   | Gen2   | Allocated |
|--------------- |--------------------- |----------:|----------:|----------:|-------:|-------:|-------:|----------:|
| **ReadExpression** | **model.IsVisible**      |  **5.740 μs** | **0.1143 μs** | **0.1564 μs** | **0.2365** | **0.0687** | **0.0153** |    **3.7 KB** |
| **ReadExpression** | **model(...)ible) [61]** | **11.665 μs** | **0.2331 μs** | **0.3629 μs** | **0.3662** | **0.1221** | **0.0305** |   **5.64 KB** |
