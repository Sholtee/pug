# Validation and Definition of Done

This guide supplements the [repository instructions](../AGENTS.md).

## Definition of Done

Before declaring completion, verify the applicable requirements:

- New files have the [standard header](Coding.md#file-headers), and documentation remains accurate after code or structure changes.
- The root `README.md` directory tree reflects added, removed, renamed, or repurposed directories, without listing individual files. File changes need a README update only when existing references or documented organization change.
- Public API additions or behavior changes have XML documentation with useful examples and current `<exception>` entries for every directly thrown exception.
- `Src/Pug/HISTORY.md` is up to date.
- Test changes satisfy [test conventions](Testing.md), including duplicate checks and the required local or independent authorship. Code changes have relevant tests and coverage collected with `Scripts/Run-Tests.ps1`.
- Required [independent review](Review.md) is complete, with findings resolved or explicitly justified and resulting changes verified. The [Small-Change Exception](../AGENTS.md#small-change-exception) still applies.
- Changed C# files have been formatted with `dotnet format` after implementation and required review changes; other file types use appropriate formatting.
- Session-owned temporary workspaces and helpers have been [cleaned up](Execution.md#workspace-isolation-and-cleanup), or retained paths and reasons are reported.

## Completion Report

- Report checks and results, the review outcome where required, relevant coverage gaps, and any unverified requirements or retained workspaces. Do not present failed or unverified checks as successful.
