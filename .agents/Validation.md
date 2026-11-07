# Validation and Definition of Done

This guide supplements the [repository instructions](../AGENTS.md).

## Definition of Done

Before declaring completion, verify the applicable requirements:

- New files have the [standard header](Coding.md#file-headers).
- Documentation remains up to date after code or structure changes, including design documentation (`Design.md` files) and public API documentation (`Src/Pug/Doc/*`).
- The root `README.md` directory tree reflects added, removed, renamed, or repurposed directories, without listing individual files.
- Public API additions or behavior changes have XML documentation with useful examples and current `<exception>` entries for every directly thrown exception.
- `Src/Pug/HISTORY.md` is up to date.
- Code changes have relevant tests and coverage collected with `Scripts/Run-Tests.ps1`.
- Required [independent review](Review.md) is complete, with findings resolved or explicitly justified and resulting changes verified. The [Small-Change Exception](../AGENTS.md#small-change-exception) still applies.
- Changed C# files have been formatted with `dotnet format` after implementation and required review changes; other file types use appropriate formatting.
- For code or test changes, the final validation pass runs the entire test suite against every declared target framework after implementation, required review changes, and formatting. Feature-specific runs alone do not satisfy this requirement.
- For code or test changes, download the latest stable coverage data from the [published coverage report](https://sholtee.github.io/pug/CoverageReport/) and compare it with actual coverage from the final full-suite validation run using equivalent collection settings and framework scope. Actual coverage must meet or exceed the latest stable coverage for each reported metric. If the data cannot be retrieved or compared, this requirement remains unverified.

## Completion Report

- Report checks and results, the review outcome where required, the coverage comparison and relevant gaps, and any unverified requirements or retained workspaces. Do not present failed or unverified checks as successful.
