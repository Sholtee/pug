# Testing

This guide supplements the [repository instructions](../AGENTS.md).

Use [Execution](Execution.md) for command setup and cleanup.

## Test Conventions

### Names and Comments

- Prefer `TestedMethod_ShouldExpectedBehavior`, or `Feature_ShouldExpectedBehavior` when no single method owns the behavior. Use exactly one `Should`.
- Keep names clear, using the fixture name for shared context and omitting redundant setup or implementation details.
- When a name needs context, add a short comment before the test attributes. Explain the scenario, expected behavior, and non-obvious setup/assertion relationships without requiring the reader to trace the code.

Comments should explain the test's purpose, without restating its name or narrating its implementation.

### Behavior and Size

Aim for roughly ten logical instructions, counting work in helpers. This is a complexity guideline, not a hard limit or line count.

- Test one behavior per case. Every assertion must help prove it; use `Assert.Multiple` when it improves diagnostics.
- Use `And` or `Or` in a name only when the relationship itself is the tested behavior.
- Parameterize inputs that share behavior and assertion structure; do not branch or loop through separate scenarios.
- Keep one `<TypeName>Tests` fixture per tested type. Group behaviors in `<TypeName>Tests.<Behavior>.cs` partial files when useful.
- Use the smallest inputs and collaborator configuration, with only the setup, actions, and assertions needed to prove the behavior.
- Extract helpers for shared setup, not to hide scenarios or satisfy the size guideline.
- Use multiple actions to test relationships such as recovery, cache invalidation, or continued use after cancellation. Keep the prerequisite state and assertions even when this exceeds the size guideline.

### Test Doubles

- Use Moq for test doubles, including delegates. Stateless callbacks used only as input data need no mock.
- Prefer `MockBehavior.Strict`.
- Configure behavior with setups; check interactions with argument matchers and verification.
- Do not recreate Moq capabilities with delegates, flags, counters, argument lists, stubs, or spies.
- Capture state in Moq callbacks only for side effects that setups and verification cannot express clearly.

### Existing Coverage and Expected Behavior

- Before adding a test, search related fixtures, cases, and assertions by API, scenario, and expected outcome.
- Reuse or extend the case that owns the behavior, splitting it if too broad. Add a separate test only for a distinct behavior, boundary, regression, or responsibility at another test level.
- Establish expected behavior from contracts and existing tests before expanding parameterized cases or test levels. Resolve uncertainty with the smallest focused check.
- Treat observed output as evidence, not the specification. Do not weaken assertions to match it.

### Assertions

- Assert contracts. Use identity, call-order, or generated-code checks only to protect an established correctness, caching, or performance guarantee.
- Derive expected results independently; do not copy the tested algorithm or compare the operation with itself through a helper.
- Do not add assertion-free or implementation-mirroring tests just to increase coverage.

## Test Authorship and Handoff

### Delegation

- Under the [Small-Change Exception](../AGENTS.md#small-change-exception), the coordinator must design and implement tests locally, without delegation.
- Otherwise, adding tests or materially changing assertions requires delegating test design and implementation to a fresh sub-agent without inherited history (`fork_turns: "none"` when available).
- For delegated code changes, finish production changes before spawning the test author. Test design and writing must not precede or overlap implementation; existing tests may still be inspected or run.
- Delegate test-only work directly when delegation is required. Routine naming or formatting edits require no delegation.
- If required sub-agents are unavailable, do the same checks locally and report the limitation.

### Brief and Responsibilities

- Provide intended behavior, contracts, constraints, repository/file paths, and completed change scope.
- The sub-agent must independently inspect existing tests and find gaps. Do not prescribe cases or use the implementation as the specification.
- The sub-agent must do the work without further delegation.
- The coordinator must review, integrate, and verify the tests, and fix production defects they reveal.

### Execution and Handoff

- Before handoff, the test author must compile and run new or changed tests, collecting required coverage in that run.
- Fix compilation errors and incorrect assertions locally. Report suspected production defects without changing the expected contract.
- Report commands, results, tested code state, workspace ownership, and cleanup status. Mark blocked tests unverified and explain the blocker.
- The coordinator must reuse passing results while relevant code and environment remain unchanged. Run only outstanding or invalidated checks under [Validation Execution](Validation.md#validation-execution).

## Unit Test Coverage

- Mark members that unit tests cannot exercise through supported production paths with `[ExcludeFromCodeCoverage]`, applied per member.
- Run affected owning fixtures with coverage; related modules may share a run. Use separate runs only when grouping would hide a coverage concern.
- Inspect assertions and coverage for changed members and affected paths; unrelated execution and aggregate percentages are insufficient.
- Use the configured collector's line and branch metrics where available. If it measures basic blocks instead of branches, label them accordingly and report branch coverage as unavailable.
- Do not add collectors or rerun validation solely for missing metrics.
- Report relevant gaps and justify exclusions. Expand coverage work beyond the change only for a concrete regression risk.

## Performance Testing Workflow

- Use the BenchmarkDotNet harness in `Tests/Pug.Perf` for performance tests, throughput comparisons, and allocation investigations. Place new benchmarks there, following its existing style.
- Keep benchmark classes focused on one measured behavior, with the `Benchmarks` suffix. Include baseline/comparison cases for regressions or alternative implementations.
- For performance-sensitive code changes, add or update focused benchmarks and run the narrowest useful filter.
- Run `Scripts/Run-PerfTests.ps1`; pass a filter as its first positional argument for focused runs, for example `.\Scripts\Run-PerfTests.ps1 "*Parser*"`.
- Report the filter, summary location, and important timing/allocation results.

The script builds `Tests/Pug.Perf/Pug.Perf.csproj` in Release and runs `Pug.Perf.dll` with `dotnet`. Optional `-RunId` defaults to a GUID. Builds and package caches go under `.dotnet/perf-tests/<run-id>`; results go under `Artifacts/BenchmarkDotNet/<run-id>`. Existing run directories are rejected, preserving other sessions and shared build outputs.
