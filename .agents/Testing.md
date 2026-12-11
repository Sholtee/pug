# Testing

Use [Validation Scope](ChangeWorkflow.md#validation-scope) to select checks and target frameworks, and [Execution](Execution.md) for prerequisites, command setup, and cleanup.

## Test Conventions

These conventions apply to .NET tests and Node.js Vitest suites.

### Names and Comments

- Use exactly one `Should` in each test name.
- In NUnit, prefer `TestedMethod_ShouldExpectedBehavior`, or `Feature_ShouldExpectedBehavior` when no single method owns the behavior.
- In Vitest, name the tested class or feature in PascalCase in `describe`, for example `Framing`. Use `ShouldExpectedBehavior` in PascalCase for `test` and `it` titles, for example `ShouldDecodeUtf8AcrossChunkBoundaries`.
- Use the fixture or suite name for shared context. Join outcomes with “and” or “or” only when their relationship is the behavior under test.
- When a name needs context, add a short comment before the case explaining the scenario or the relationship between setup and assertions.

### Behavior and Size

Aim for roughly ten logical instructions, counting work in helpers. This is a complexity guideline, not a hard limit or line count.

- Test one behavior per case. Every assertion must help prove it. Split outcomes that can fail independently.
- Parameterize inputs that share behavior and assertion structure. Do not branch or loop through separate scenarios. In Vitest, use `test.each` or `it.each` and append the distinguishing input or case label in parentheses, for example `ShouldRejectInvalidReply(%s)`.
- In .NET, keep one `<TypeName>Tests` fixture per tested type. Group behaviors in `<TypeName>Tests.<Behavior>.cs` partial files when useful.
- Use the smallest inputs and collaborator configuration, with only the setup, actions, and assertions needed to prove the behavior.
- Extract helpers for shared setup, not to hide scenarios or satisfy the size guideline.

### Test Doubles

#### Node.js

- Use Vitest mocks to isolate the code under test from its dependencies when needed.
- In integration tests, use the real components whose interaction the test verifies.
- Register cleanup as soon as a test acquires a resource.

#### .NET

- Use Moq for test doubles, including delegates. Stateless callbacks used only as input data need no mock.
- Prefer `MockBehavior.Strict`.
- Configure behavior with setups; check interactions with argument matchers and verification.
- Do not recreate Moq capabilities with delegates, flags, counters, argument lists, stubs, or spies.
- Capture state in Moq callbacks only for side effects that setups and verification cannot express clearly.

### Existing Coverage and Expected Behavior

- Before adding a test, search related fixtures, cases, and assertions by API, scenario, and expected outcome.
- Reuse or extend the case that owns the behavior, splitting it if too broad. Add a separate test only for a distinct behavior, boundary, regression, or component responsibility. Cover a distinct component responsibility even if a broader test exercises the same path.
- Establish expected behavior from contracts and existing tests before expanding parameterized cases or test levels. Resolve uncertainty with the smallest focused check.
- Treat observed output as evidence, not the specification. Do not weaken assertions to match it.

### Assertions

- Assert required behavior and output, including the responsibilities of internal components.
- Derive expected results independently; do not copy the tested algorithm or compare the operation with itself through a helper.
- Do not add assertion-free tests or require implementation choices that can change without affecting required behavior or output.

### NUnit Assertion Layout

Keep short, readable NUnit constraint assertions on one line, including simple calls in the actual value and fluent constraints. This is an exception to the [invocation layout](Coding.md#invocation-and-initializer-layout) and [fluent chain layout](Coding.md#fluent-call-chains).

```csharp
Assert.That(code.ToCode(), Is.EqualTo(expected));
Assert.That(actual, Is.GreaterThan(0).And.LessThan(10));
```

Expand long or complex assertions, block lambdas, and initializer arguments. Use `Assert.Multiple` when it improves diagnostics and keep its blocks multiline.

## Test Authorship and Handoff

Use the [fixture conventions](#behavior-and-size) and [change workflow](ChangeWorkflow.md#implementation-review-and-tests) to determine who writes the tests and when.

1. For delegated tests, give the author the [shared handoff brief](ChangeWorkflow.md#review-and-test-handoffs) and leave case selection to them. The author inspects existing tests, finds gaps, and implements the cases without further delegation.
2. Before handoff, the author runs the selected checks for new or changed tests and collects the required coverage in that run. They fix test compilation errors and incorrect assertions and report suspected production defects against the expected contract.
3. The author reports commands, results, tested code state, workspace ownership, cleanup status, and any [blocked checks](Execution.md#missing-prerequisites).
4. The main agent reviews and integrates delegated tests, fixes any production defects they reveal, and verifies the result under [validation execution](ChangeWorkflow.md#validation-execution).

## Unit Test Coverage

- In .NET, mark members that unit tests cannot exercise through supported production paths with `[ExcludeFromCodeCoverage]`, applied per member.
- Use `./Scripts/Run-Tests.ps1` to collect coverage for the affected fixtures and suites. It runs both .NET and Node.js tests by default. Use `-Platform DotNet` or `-Platform Node` to select one platform.
- Use `-Filter` to pass a .NET test filter expression and a Vitest filename filter to the selected platforms. For example, `-Filter 'Framing'` selects matching tests on both platforms.
- For both focused and full-suite runs, inspect the final diff alongside the report and test assertions to verify that tests exercise the new executable lines and paths and assert their behavior.
- Use the configured collector's line and branch metrics where available. If it measures basic blocks instead of branches, label them accordingly and report branch coverage as unavailable.
- Do not add collectors or rerun validation solely for missing metrics.
- Report relevant gaps and justify exclusions. Expand coverage work beyond the change only for a concrete regression risk.

## Performance Testing Workflow

- Use the BenchmarkDotNet harness in `DotNet/Tests/Pug.Perf` for performance tests, throughput comparisons, and allocation investigations. Place new benchmarks there, following its existing style.
- Keep benchmark classes focused on one measured behavior, with the `Benchmarks` suffix. For comparisons across code changes, follow the [before-and-after procedure](ChangeWorkflow.md#performance-review). Use separate benchmark cases when comparing alternatives available in the same revision.
- Reuse a benchmark that exercises the affected hot path, or add or adapt one when needed. Run the narrowest useful filter.
- Run `Scripts/Run-PerfTests.ps1`; pass a filter as its first positional argument for focused runs, for example `.\Scripts\Run-PerfTests.ps1 "*Parser*"`.
- Report the filter, summary location, and important timing/allocation results.

The runner builds in Release and writes results under `Artifacts/BenchmarkDotNet`.
