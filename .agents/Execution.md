# Execution and Workspace Management

This guide supplements the [repository instructions](../AGENTS.md).

## Running Commands

- Run finite commands through `Scripts/Watch-Command.ps1`; it terminates runs after 90 seconds without output. Use normal or detailed output so active runs are not mistaken for stalls.
- Example: `.\Scripts\Watch-Command.ps1 { .\Scripts\Run-Tests.ps1 -RunId '<unique-id>' -Filter '<filter>' -Framework '<framework>' }`.
- After each run, check the reported child PIDs. Confirm ownership, terminate any remaining run-owned processes and descendants with `Kill($true)`, and verify exit before cleanup.

## Workspace Isolation and Cleanup

- Keep build outputs, intermediates, caches, CLI state, and temporary files in unique task-owned workspaces under `.dotnet`. Reuse compatible sequential work; isolate parallel or incompatible runs.
- `Run-Tests.ps1 -RunId <unique-id>` creates `.dotnet/tests/<unique-id>` and `Artifacts/Tests/<unique-id>`. Omit `-RunId` for a generated GUID; let the runner create the directories.
- Follow repository runners' run-ID and directory rules; direct commands must provide equivalent isolation. Never reuse another task's workspace.
- Before finishing, preserve useful results under `Artifacts`, then remove owned temporary workspaces and helpers after their processes exit, including failed or cancelled runs.
- Before deletion, verify resolved absolute paths are inside the repository and owned by this task. Use PowerShell-native operations with `-LiteralPath`; never delete shared caches, the entire `.dotnet` directory, or another task's files.
- Verify cleanup and report retained paths and reasons. Retain workspaces the user requests or ongoing work needs; transfer ownership and cleanup responsibility at handoff.

## Formatting

- After implementation and required review fixes, run `dotnet format Pug.slnx --include <changed C# files>` through the monitor in the isolated workspace.
- Resolve project-loading or missing-reference failures before accepting formatting as complete; exit code zero alone is insufficient.
