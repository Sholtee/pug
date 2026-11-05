# Testing

This guide supplements the [repository instructions](../AGENTS.md).

## Test Conventions

Prefer `TestedMethod_ShouldExpectedBehavior` for test method names so the exercised API and expected result are explicit. When the behavior is not owned by one method, use `Feature_ShouldExpectedBehavior` instead. Keep exactly one `Should` as the separator, use the fixture name for shared subject context, and omit redundant setup details and implementation steps; do not shorten names at the expense of clarity.

When a test's behavior is not straightforward from its name, add a concise comment directly above the test, before its attributes. Explain the scenario, expected behavior, and any non-obvious relationship between the setup and assertions so a reader can understand the test's purpose without tracing the implementation. Keep the name clear; use the comment for context that does not fit naturally in the name, and avoid merely restating the name or narrating the test code.

Each test case must verify one behavior, and every assertion must contribute to verifying it. Put independently meaningful behaviors in separate cases from the start. Treat `And` or `Or` in a test name as a prompt to check for combined behaviors; keep a combined name only when the relationship itself is the behavior under test. Use parameterized cases when inputs vary but the behavior and assertion structure are the same, rather than branching or looping through separate scenarios inside a test. Multiple assertions are acceptable when they jointly verify that same behavior; use `Assert.Multiple` when it provides clearer diagnostics. Organize fixtures and files by responsibility. Place each test in the fixture that owns the affected behavior.

Keep tests small, using only the setup, actions, and assertions needed to demonstrate their behavior. Roughly ten logical instructions is a useful size guideline, not a hard threshold or a line-count limit; include work hidden in helpers when judging complexity. Use the smallest input and collaborator configuration that demonstrates the behavior. Extract helpers for useful shared setup, not to hide multiple scenarios or meet the size guideline.

Use multiple actions when their relationship is the behavior under test, such as recovery after failure, cache invalidation after an edit, or continued usability after cancellation. Preserve the prerequisite state and assertions needed to prove that relationship, even when the test exceeds the size guideline.

Before writing a test, establish how production execution can reach the scenario through supported entry points and relevant contracts. Include legitimate failure paths such as malformed user input, cancellation, I/O failures, and custom collaborators. Do not manufacture intermediate states that production execution cannot reach merely to exercise a branch. Internal APIs or mocks alone do not make a scenario artificial, but the scenario they model must be reachable.

Use Moq for test doubles, including delegates and other mockable collaborators. Configure behavior through setups and express interaction expectations with argument matchers and verification. Do not reproduce capabilities Moq provides with local delegates, captured flags, counters, argument lists, or hand-written stubs or spies. Use Moq callbacks with captured state only when necessary to model a side effect that setups and verification cannot express clearly. Simple stateless callbacks used only as input data do not require mocking.

Before adding a test, inspect the related fixtures, parameterized cases, and assertions for existing coverage of the intended behavior. Search by the exercised API, scenario, and expected outcome, not only by test name. Reuse or extend an existing case when it already owns the behavior; split an overly broad test when necessary. Add a separate test only for a distinct behavior, boundary, regression, or responsibility at another test level.

Establish expected behavior from the relevant contracts and existing tests before spreading a scenario across parameterized cases or test levels. Resolve uncertain premises with the smallest focused check. Observed output is evidence to investigate, not automatically the expected result; do not weaken assertions merely to match the implementation.

Assert contractual behavior rather than incidental implementation details. Use identity, call-order, or generated-code assertions only when they protect an established correctness, caching, or performance guarantee. Derive expected results independently of the operation under test; do not reproduce its algorithm to calculate its expected output or compare it with itself through a helper. Do not add assertion-free or implementation-mirroring tests to improve coverage numbers.

## Test Authorship and Handoff

For changes covered by the [Small-Change Exception](../AGENTS.md#small-change-exception), the coordinating agent must design and implement tests locally without delegating these activities.

When adding tests or materially changing their assertions outside the [Small-Change Exception](../AGENTS.md#small-change-exception), the coordinating agent must delegate test design and implementation to a fresh sub-agent without inherited conversation history (`fork_turns: "none"` when available). For code changes requiring delegation, finish the production-code modification before spawning this sub-agent; do not start test design or test writing ahead of or in parallel with implementation. Existing tests may be inspected and run during implementation. For test-only tasks requiring delegation, delegate directly without a production-code prerequisite.

Provide the intended behavior, relevant contracts and constraints, repository and file paths, and the completed change scope. Have the sub-agent independently inspect existing tests and identify missing cases; do not prescribe the implementation session's case list or treat the implementation as the specification. The assigned sub-agent performs this work directly without delegating it again. The coordinating agent remains responsible for reviewing, integrating, and verifying the tests, including fixing production defects they reveal. If required sub-agents are unavailable, perform the same checks locally and report the limitation. Routine naming or formatting edits do not require delegation.

The agent responsible for test implementation must compile and run the new or changed tests before handing them back, collecting required coverage in that run. Resolve compilation errors and incorrect assertions locally; report suspected production defects without changing the expected contract. Include commands, results, code state tested, and workspace ownership and cleanup status in the handoff. If execution is blocked, mark the tests unverified and report the blocker. The coordinating agent must reuse passing results when the relevant code and environment remain unchanged; run only outstanding checks or checks invalidated by later changes under [Validation Execution](Validation.md#validation-execution).

## Unit Test Coverage

Members that unit tests cannot exercise through supported production paths must be marked with `[ExcludeFromCodeCoverage]`. Apply the attribute to the individual member so reachable members of the same type stay in coverage.

Run the fixtures responsible for the affected behavior with coverage. Related modules may share one focused fixture-group run; separate runs are needed only when attribution would otherwise hide a coverage concern. Inspect assertions and coverage of changed members and their affected paths. Incidental execution by unrelated tests or a high aggregate percentage is insufficient.

Use the configured collector's line and branch metrics where available; when it exposes basic-block coverage instead of branch coverage, identify that distinction and report branch coverage as unavailable. Do not add a collector or repeat validation solely to obtain a missing metric. Report gaps relevant to the change and justify intentional exclusions. Existing uncovered paths outside the change do not require a module-wide audit, an exhaustive gap catalogue, or unrelated tests; expand only when they reveal a concrete regression risk.
