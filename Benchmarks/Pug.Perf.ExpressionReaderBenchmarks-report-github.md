```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26100.33158/24H2/2024Update/HudsonValley) (Hyper-V)
AMD EPYC 7763 2.44GHz, 1 CPU, 2 logical cores and 1 physical core
.NET SDK 10.0.400
  [Host]     : .NET 10.0.11 (10.0.11, 10.0.1126.37416), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.11 (10.0.11, 10.0.1126.37416), X64 RyuJIT x86-64-v3


```
| Method         | Expression           | Mean      | Error     | StdDev    | Gen0   | Gen1   | Gen2   | Allocated |
|--------------- |--------------------- |----------:|----------:|----------:|-------:|-------:|-------:|----------:|
| **ReadExpression** | **model.IsVisible**      |  **5.697 μs** | **0.1129 μs** | **0.1691 μs** | **0.2365** | **0.0687** | **0.0153** |    **3.7 KB** |
| **ReadExpression** | **model(...)ible) [61]** | **12.681 μs** | **0.2397 μs** | **0.2665 μs** | **0.3662** | **0.1221** | **0.0305** |   **5.64 KB** |
