# Validation and Definition of Done

This guide supplements the [repository instructions](Repository.md).

## Small-Change Exception

For localized, low-risk changes, the coordinating agent must design and implement any required tests locally. Skip a separate simplification review.

Assess the complete change, including related test work. For test-only changes, apply the criteria to the tested behavior and the assertion changes.

- **Scope.** Keep the change to one concern within a component and its immediate callers. Use two production logic files and roughly 25 changed lines of production logic as guidelines. Exclude formatting, comments, and mechanical edits from the line count.
- **Design.** Avoid new abstractions, shared state, dependencies, or shifts in responsibility between components.
- **Risk.** Preserve public contracts, concurrency, ownership, lifetime, cancellation guarantees, cache invalidation, security, and established performance guarantees.

Before escalating, identify the concrete risk, design change, or unresolved correctness or coverage concern. Apply the fresh-agent delegation requirements in the [testing](Testing.md) and [review](Review.md) guides when the complete change falls outside the exception. Evaluate related edits together and reassess if the scope grows.

### Examples

- Moving a guard or adjusting failure handling for invalid internal input can qualify with immediate caller updates and supporting resource, generated-accessor, documentation, or test edits.
- A mechanical rename of an internal helper can qualify even when its callers span several files.
- A one-line change to cache invalidation falls outside the exception.
- Adding a test for a localized input boundary can qualify. Changing assertions to allow a stale result after concurrent cache invalidation falls outside the exception.

## Working Tree and Delegation

- Check the working tree before editing. Preserve pre-existing changes, including edits in files the task also touches.
- Give the test author and reviewer the same base commit and task scope. At each handoff, identify the task-owned files or diff hunks and distinguish any pre-existing edits in those files.

## Validation Execution

- Prefer targeted tests during development; broaden validation only for a concrete concern. The final full-suite and coverage requirements in the [Definition of Done](#definition-of-done) still apply.

### Checks by Change Type

Run every matching check alongside the [Definition of Done](#definition-of-done). A single run can satisfy both requirements when they call for the same check.

| Change | Check |
| --- | --- |
| DocFX build logic or inputs, including public documentation, public API XML comments, configuration, and templates | `Scripts/Build-Docs.ps1` |
| Package metadata, contents, dependencies, packaging logic, or target frameworks | `Scripts/Run-IntegrationTests.ps1` |
| Material changes to repeated work, traversal, allocations, or caching on an established hot path | A focused benchmark with `Scripts/Run-PerfTests.ps1` using the [performance testing workflow](Testing.md#performance-testing-workflow) |

## Definition of Done

Before declaring completion, verify the applicable requirements:

- New files follow the [file-header rules](Coding.md#file-headers).
- Documentation remains up to date after code or structure changes, including design documentation (`Design.md` files) and public API documentation (`Src/Pug/Doc/*`).
- The root `README.md` directory tree reflects added, removed, renamed, or repurposed directories, without listing individual files.
- Public API additions or behavior changes have XML documentation with useful examples and current `<exception>` entries for every directly thrown exception.
- `Src/Pug/HISTORY.md` is up to date.
- Code changes have relevant tests and coverage collected with `Scripts/Run-Tests.ps1`.
- Required [independent review](Review.md) is complete, with findings resolved or explicitly justified and resulting changes verified. The [Small-Change Exception](#small-change-exception) still applies.
- Changed C# files have been formatted with `dotnet format` after implementation and required review changes; other file types use appropriate formatting.
- For code or test changes, run both test suites after implementation, required review changes, and formatting. Use `Scripts/Run-Tests.ps1` for unit tests and `Scripts/Run-IntegrationTests.ps1` for package integration tests. Run each suite in full against every target framework declared by its test projects.
- For code or test changes, use the `master` branch run that generated the [coverage report currently published on GitHub Pages](https://sholtee.github.io/pug/CoverageReport/) as the baseline. Download the coverage data from that report and compare it with coverage from the final `Scripts/Run-Tests.ps1` run using equivalent collection settings and framework scope. Actual coverage must meet or exceed the published baseline for each reported metric. If the data cannot be retrieved or compared, this requirement remains unverified.

## Completion Report

- Report checks and results, the review outcome where required, the coverage comparison and relevant gaps, and any unverified requirements or retained workspaces. Do not present failed or unverified checks as successful.
