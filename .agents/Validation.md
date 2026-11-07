# Validation and Definition of Done

This guide supplements the [repository instructions](Repository.md).

## Small-Change Exception

For small, localized, low-risk changes, the coordinating agent must design and implement tests locally. Do not delegate these activities. Simplification review is not required; do not add a separate local or delegated simplification-review step. Apply this exception when the change meets the following criteria:

- **Scope:** one localized concern within a component and its immediate callers, normally touching no more than two production logic files.
- **Size:** roughly 25 changed lines of production logic or fewer, excluding formatting, comments, and mechanical edits. This is a guideline, not proof of simplicity.
- **Design:** no new abstraction, shared state, dependency, or architectural redistribution of responsibilities between components.
- **Risk:** no changes to public contracts, concurrency, ownership, lifetime, cancellation guarantees, cache invalidation, security, or established performance guarantees.

Relocating an existing guard, updating its immediate callers, or changing failure handling for invalid internal input does not by itself constitute an architectural responsibility change. Supporting resource, generated-accessor, documentation, and localized test updates do not by themselves make the change substantive. The scope, design, and risk criteria still apply.

Assess the complete change, including related test work. For test-only tasks, assess the tested behavior and assertion changes against the same scope, design, risk, and testing criteria; the absence of production changes does not establish eligibility.

Before escalating beyond this exception, identify the concrete risk, design change, or unresolved correctness or coverage concern that warrants escalation. File count or a changed internal contract alone is insufficient. Apply the fresh-agent delegation requirements in the [testing](Testing.md) and [review](Review.md) guides only when that assessment places the change outside this exception. Reassess if the task grows; do not split a larger change into smaller edits to qualify.

## Validation Execution

- Prefer targeted tests during development; broaden validation only for a concrete concern. The final full-suite and coverage requirements in the [Definition of Done](#definition-of-done) still apply.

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
