# Change Workflow

## Implementation, Review, and Tests

This section applies only to C# changes.

When the task includes production changes, follow these steps:

1. The main agent finishes the production implementation. Existing tests can be inspected or run during implementation.
2. If the change introduces a type or method with nontrivial logic, delegate [simplification review](#simplification-review).
3. If the change affects a hot path, delegate [performance review](#performance-review) after any simplification review finishes.
4. After the applicable reviews finish, design and write behavioral tests. Delegate test design and implementation when a new fixture or fixture partial file is needed. The main agent may write tests in existing fixture files. Follow [test authorship and handoff](Testing.md#test-authorship-and-handoff).

For a test-only task, the main agent designs and writes the tests directly, including any new fixtures or fixture partial files.

For either review, inspect the implementation and its callers, and preserve the intended behavior and established guarantees in any edits.

### Simplification Review

- Inspect the new types or methods for unnecessary state or abstractions, duplicated logic, and control flow that can be simplified.
- Before removing a guard or branch, or moving work to another method, check what each caller already guarantees and what behavior it relies on.
- When a helper takes a flag or produces an optional result, identify which callers need the optional work. If a caller already knows when to do that work and has the data it needs, consider whether doing it in the caller would make the code simpler.
- Implement in-scope simplifications that make the code easier to follow. Hand back the edits and their rationale, or report that the implementation already has a clear design.

### Performance Review

- Inspect the affected hot path for avoidable work, including repeated traversal, allocation, and copying.
- Measure a candidate optimization using the [performance testing workflow](Testing.md#performance-testing-workflow).

  1. Before changing production code, run a representative benchmark against the implementation received at handoff. Save the report as the baseline. Do not copy the old logic into the benchmark.
  2. Apply the optimization to production code, then rerun the same benchmark with the same inputs and settings.

- Hand back the optimization only if the measurements demonstrate a gain beyond run-to-run variation. Report the before-and-after results and tradeoffs with the benchmark report.
- If no candidate demonstrates a gain, discard only the reviewer's own experimental edits and report the outcome, including any [blocked benchmark](Execution.md#missing-prerequisites).

### Review and Test Handoffs

- Assign each delegated review or test-writing task to a fresh agent without inherited conversation history (`fork_turns: "none"` when available).
- Use the same base commit and task scope for all handoffs. Provide the intended behavior, contracts, constraints, accepted tradeoffs, relevant paths, and current task diff. Include earlier reviewers' edits and identify pre-existing changes in shared files.

## Validation Scope

- Run the owning fixtures and directly affected consumer checks on frameworks that exercise the changed behavior, contracts, or build settings.
- Broaden checks for an identified risk, a failure, or impact that cannot be bounded. Select full unit suites, integration suites, and framework matrices independently when focused checks are insufficient or the user requests them.

## Validation Execution

- Run the selected checks using the [documented tools and prerequisites](Execution.md#validation-tools).
- Verify the final state after implementation and review fixes. Reuse passing results when subsequent edits or environment changes cannot affect them. Stop once the selected checks pass and any identified concerns are resolved.

## Definition of Done

Before declaring completion, verify the applicable requirements:

- New files follow the [file-header rules](Coding.md#file-headers).
- Affected documentation, including public API comments, the directory tree, and package history, meets the [documentation conventions](Documentation.md).
- The applicable reviews and test handoffs are complete, and the [selected checks](#validation-scope) pass on the final implementation.
- Tests cover new executable code, with any exclusions justified under [unit test coverage](Testing.md#unit-test-coverage).
- Changed C# files pass the [formatting check](Execution.md#formatting). Other changed files use formatting appropriate to their type.

## Completion Report

Report which checks you selected and why, their results, applicable review outcomes, coverage and relevant gaps, and any unmet requirements. For [blocked checks](Execution.md#missing-prerequisites), identify the check and its missing prerequisite so the reader can distinguish it from checks outside the change's scope.
