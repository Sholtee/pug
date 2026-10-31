# Validation and Workspace Management

This guide supplements the [repository instructions](../AGENTS.md).

## Validation Execution

For all change sizes, choose validation from the changed behavior and concrete risks. Run affected owning fixtures on a suitable framework, collecting coverage in the same invocation. Related fixtures may share one filter and run. Additional frameworks or the full suite require a concrete concern, such as framework-specific code, changed public behavior, or shared infrastructure; state it before expanding scope. Documentation-only edits normally need only a diff and relevant link/content checks.

Complete implementation and test edits before routine validation. Run earlier focused checks only when they resolve an implementation uncertainty or satisfy the required test-authoring/review handoff. After any required review, perform only outstanding or invalidated checks. A passing run from the implementation or test-authoring agent counts when the relevant code and environment remain unchanged. Do not add a second run merely to call it final, and do not start broad validation while substantive edits are still expected.

For a small change, normally use one focused test/coverage invocation and one formatting pass. Formatting may follow tests to reuse their restored workspace; a no-op or whitespace-only diff does not require another build or test run. Behavior-affecting revisions require the affected checks again. The same reuse rule applies to substantive changes without replacing their required independent test authorship and review.

Use repository scripts and documented options first. `Scripts/Run-Tests.ps1` supports `-Filter`, `-Framework`, and `-Verbosity`; see the [unit test instructions](../README.md#tests). If a runner lacks a needed option, prefer a direct supported command inside the existing monitor. Do not create helpers merely for environment setup, filters, framework selection, or logging, and do not shadow executables or rewrite command forwarding.

### Environment prerequisites

Configure one task-local environment before invoking SDK tools, including the safeguards in [Global Computer State](../AGENTS.md#global-computer-state-changes-prohibited). Keep CLI homes, package/tool and HTTP caches, temporary files, and other mutable tool state inside owned workspaces. Reuse this environment for compatible sequential commands; do not repeat setup discovery or prerequisite checks while it remains unchanged.

Check the executables actually invoked by the runner and its build targets in their child-process environment. This repository requires `dotnet`, `git` for commit metadata, and `pwsh` for package-icon generation. On Windows, use a short process-scoped `PATH` containing their resolved directories, required Windows directories, and any other tools the workflow needs. A long inherited `PATH` can break command-shell lookup even when PowerShell resolves the executables. Verify lookup through `cmd /d /c "where git pwsh dotnet"` inside the monitor environment; parent-shell `Get-Command` alone is insufficient. Never persist these environment changes.

### Formatting and failures

For changes involving the library and its callers, default to `dotnet format Pug.slnx --include <changed C# files>` in the isolated environment. Use `--no-restore` only when assets are current for every loaded project. Capture diagnostic verbosity on the first attempt in an unverified environment so a failed project load can be diagnosed without another formatting run.

A formatter exit code of zero does not establish success when workspace loading failed or references are missing. Inspect the first load error before changing project scope or retrying. Treat edits from that failed run as untrusted, especially removed imports; undo only formatter-introduced edits and preserve existing work. Confirm the repaired environment with the smallest failing operation before running formatting again; for a Git metadata failure, use the `AddCommitHash` MSBuild target.

Classify failures as setup, compilation, assertions, or timeout failures. Fix the observed cause and verify setup corrections in the exact failing child environment before another expensive run. When a build succeeds, collect independent targeted test failures before another correction cycle unless an earlier failure makes later results unreliable. After two failed setup corrections, reassess instead of extending helpers or developing validation infrastructure; complete feasible checks and report any remaining limitation.

## Build Workspace Isolation and Session Cleanup

Use the repository's ignored `.dotnet` directory for temporary workspaces under unique task-owned run IDs. Compatible sequential formatting, build, test, and fix iterations belong to one validation workflow and may reuse its restored packages, CLI/tool state, and current build assets. Do not allocate a fresh cache or CLI home merely because the next command is a different validation step. Parallel workflows, incompatible configurations, and clean baseline comparisons require separate mutable workspaces. For direct commands, configure equivalent output and intermediate isolation rather than writing into shared build directories.

Honor repository scripts' directory creation and reuse rules. Do not pre-create a run directory a runner requires to be absent; put prerequisite CLI state in an owned companion directory when necessary. A required fresh run directory does not by itself require replacing reusable task-local tool state. Retain results separately for each attempt, rebuild behavior-affecting changes, and use no-build or no-restore options only while their prerequisites remain current.

Record the run IDs, attempt identifiers, absolute workspace paths, and process diagnostics reported by the monitor. Never reuse or overwrite another workflow's workspace. Transfer ownership of the same workflow between agents only after its monitored commands and child processes have exited; include the paths, validation evidence, and cleanup responsibility in the handoff. Isolation prevents concurrent sessions from interfering with each other's builds and makes cleanup ownership explicit.

Before finishing a task or ending a session, clean up the temporary workspaces and helper files created by that session, including those from failed or cancelled runs:

- Wait for the monitored command to finish and check its reported child PIDs under [Build, Test, and .NET Process Cleanup](#build-test-and-net-process-cleanup) before removing its workspace; never terminate unrelated processes to release files.
- Preserve useful results under the appropriate `Artifacts` location. Prefer runner-produced reports and concise completion notes; do not create a separate hand-written report for routine success. Check any evidence needed outside the temporary workspace before removing it.
- Before recursive removal, resolve and verify every absolute target path is within the repository and belongs to a workspace or temporary path recorded for this session. Use PowerShell-native operations with `-LiteralPath`. Never recursively delete the entire `.dotnet` directory, shared caches, or other sessions' workspaces.
- Preserve a workspace when the user explicitly requests it or an ongoing workflow or handoff still needs it. Pass ownership and cleanup responsibility along with the handoff; context compaction is not a session end.
- Verify cleanup succeeded. If files must remain because they are still needed, locked, or ownership is uncertain, report their paths and the reason in the completion report instead of broadening the cleanup.

## Build, Test, and .NET Process Cleanup

Run finite build, test, formatting, and performance commands through `Scripts/Watch-Command.ps1` to monitor output and terminate frozen sessions after 90 seconds of silence. For example: `./Scripts/Watch-Command.ps1 { ./Scripts/Run-Tests.ps1 }`. The command runs in a separate PowerShell process at the repository root; define required shell variables inside the script block or pass process-scoped environment settings inherited by it. Capture needed command logs inside that block, before the monitor's exit handling. Do not use the monitor for interactive commands or long-lived preview servers.

Use normal or detailed console output for monitored test runs so a healthy suite is not mistaken for a stall; `Run-Tests.ps1` defaults to normal verbosity. If `Watch-Command` terminates a command after a silence timeout, investigate the cause before retrying.

After each run, check the monitor's `Child process IDs:` list. If it contains any children still running, confirm they belong to the run, terminate them and their descendants with `Kill($true)`, and verify they exited before removing the run's workspace. An empty list requires no child cleanup. Report any processes terminated manually or cleanup failures.

## Performance Testing Workflow

When asked to performance test, benchmark, compare throughput, or investigate allocations, use the BenchmarkDotNet harness in `Tests/Pug.Perf`.

Place new performance tests in `Tests/Pug.Perf`. Follow the existing benchmark style: keep each benchmark class focused on the behavior being measured, name benchmark classes with the `Benchmarks` suffix, and include baseline/comparison cases when investigating a regression or alternative implementation.

Run performance tests with `Scripts/Run-PerfTests.ps1`. Pass a BenchmarkDotNet filter as the first positional argument when a focused run is enough, for example `.\Scripts\Run-PerfTests.ps1 "*Parser*"`.

The performance script builds `Tests/Pug.Perf/Pug.Perf.csproj` in Release and runs the generated `Pug.Perf.dll` with `dotnet`. It accepts an optional `-RunId` (a GUID by default), isolates builds and package caches under `.dotnet/perf-tests/<run-id>`, and writes BenchmarkDotNet output under `Artifacts/BenchmarkDotNet/<run-id>`. Existing run directories are rejected; other sessions and shared build outputs are preserved.

For performance-sensitive code changes, add or update focused benchmarks and run the narrowest useful filter. Report the filter used, the benchmark summary location, and the important timing/allocation results.
