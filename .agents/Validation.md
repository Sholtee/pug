# Validation and Workspace Management

This guide supplements the [repository instructions](../AGENTS.md).

## Validation Execution

Use this order for code changes: complete implementation and test migration, run focused checks, resolve any required independent review findings, run applicable formatting, then perform any remaining required validation. Do not start the full suite while implementation or review changes are still expected. After a revision, repeat only checks affected by that revision; repeat broader validation when its results could have been invalidated.

For changes covered by the [Small-Change Exception](../AGENTS.md#small-change-exception), run the affected owning fixtures on a suitable framework and apply relevant formatting. Collect required coverage in the same focused run. Additional frameworks or the full suite require a concrete concern, such as framework-specific code, changed public behavior, shared infrastructure, or broader regression risk. State that concern before expanding validation. A changed branch or test assertion alone does not require broader validation, and passing checks need not be repeated merely to label them final.

Before an expensive validation workflow, check the prerequisites it actually needs with cheap commands. Verify executable resolution and required environment settings in the same child-process environment used by the runner, including nested shells launched by build targets; locating an executable in the parent shell alone is insufficient. Keep setup changes local to the process or owned workspace and avoid modifying persistent user settings.

Classify failures as environment/setup, compilation, assertions, or timeout failures. Before retrying, identify the cause and verify the proposed correction with the smallest useful check. For setup failures, that check must run in the exact failing child-process environment before another expensive validation attempt. Do not repeat an unchanged command after a deterministic failure. When a build succeeds, collect failures from independent targeted groups before starting another correction cycle, unless an earlier failure makes later results unreliable. Once checks pass, do not repeat them without a relevant change or unresolved concern.

After two setup failures, reassess the validation approach. Do not keep extending helper scripts or turn a localized change into validation-infrastructure development. Complete the justified checks that remain feasible and report any unresolved limitation precisely.

Use repository scripts and documented runner options first. `Scripts/Run-Tests.ps1` supports `-Filter`, `-Framework`, and `-Verbosity`; see the [unit test instructions](../README.md#tests). If a runner lacks a needed option, prefer a direct supported command inside the existing monitor.

Do not create a helper script merely to set environment variables, supply a test filter, select a framework, or capture output. Create temporary orchestration only for an essential capability that cannot reasonably be expressed by an existing runner or one direct invocation. Do not shadow executables or rewrite command forwarding to adjust logging. Follow [Build Workspace Isolation and Session Cleanup](#build-workspace-isolation-and-session-cleanup) when reusing or handing off a validation workspace.

## Build Workspace Isolation and Session Cleanup

Use the repository's ignored `.dotnet` directory for temporary agent build workspaces. Allocate a fresh, uniquely identified directory under `.dotnet/<workflow>/<run-id>` for each independent build, test, performance, packaging, or documentation workflow. A workflow may include sequential build, fix, and test iterations in the same exclusively owned workspace; a new command or retry does not by itself require a new workspace. Parallel workflows, incompatible build configurations, and clean baseline comparisons require separate workspaces. Keep build outputs, intermediate files, restored package caches, and any temporary CLI state or helper files isolated within the owned workspace. For direct commands, configure equivalent isolation rather than writing into shared build directories.

Prefer repository scripts and their supported reuse mechanisms. If a runner rejects existing run IDs, continue using fresh IDs until reuse is explicitly supported; do not bypass its check. Within a reusable workflow, retain results separately for each attempt, rebuild changed code, and use no-build or no-restore options only while their prerequisites remain current.

Record the run IDs, attempt identifiers, absolute workspace paths, and process diagnostics reported by the monitor. Never reuse or overwrite another workflow's workspace. Transfer ownership of the same workflow between agents only after its monitored commands and child processes have exited; include the paths, validation evidence, and cleanup responsibility in the handoff. Isolation prevents concurrent sessions from interfering with each other's builds and makes cleanup ownership explicit.

Before finishing a task or ending a session, clean up the temporary workspaces and helper files created by that session, including those from failed or cancelled runs:

- Wait for the monitored command to finish and check its reported child PIDs under [Build, Test, and .NET Process Cleanup](#build-test-and-net-process-cleanup) before removing its workspace; never terminate unrelated processes to release files.
- Preserve useful test, coverage, benchmark, diagnostic, package, and documentation results under the appropriate `Artifacts` location. Copy any evidence needed for the completion report out of the temporary workspace before removing it.
- Before recursive removal, resolve and verify every absolute target path is within the repository and belongs to a workspace or temporary path recorded for this session. Use PowerShell-native operations with `-LiteralPath`. Never recursively delete the entire `.dotnet` directory, shared caches, or other sessions' workspaces.
- Preserve a workspace when the user explicitly requests it or an ongoing workflow or handoff still needs it. Pass ownership and cleanup responsibility along with the handoff; context compaction is not a session end.
- Verify cleanup succeeded. If files must remain because they are still needed, locked, or ownership is uncertain, report their paths and the reason in the completion report instead of broadening the cleanup.

## Build, Test, and .NET Process Cleanup

Run finite build, test, and performance commands through `Scripts/Watch-Command.ps1` to monitor output and terminate frozen sessions after 90 seconds of silence. For example: `./Scripts/Watch-Command.ps1 { ./Scripts/Run-Tests.ps1 }`. The command runs in a separate PowerShell process at the repository root; define any required variables inside the script block. Do not use the monitor for interactive commands or long-lived preview servers.

Use normal or detailed console output for monitored test runs so a healthy suite is not mistaken for a stall; `Run-Tests.ps1` defaults to normal verbosity. If `Watch-Command` terminates a command after a silence timeout, investigate the cause before retrying.

After each run, check the monitor's `Child process IDs:` list. If it contains any children still running, confirm they belong to the run, terminate them and their descendants with `Kill($true)`, and verify they exited before removing the run's workspace. An empty list requires no child cleanup. Report any processes terminated manually or cleanup failures.

## Performance Testing Workflow

When asked to performance test, benchmark, compare throughput, or investigate allocations, use the BenchmarkDotNet harness in `Tests/Pug.Perf`.

Place new performance tests in `Tests/Pug.Perf`. Follow the existing benchmark style: keep each benchmark class focused on the behavior being measured, name benchmark classes with the `Benchmarks` suffix, and include baseline/comparison cases when investigating a regression or alternative implementation.

Run performance tests with `Scripts/Run-PerfTests.ps1`. Pass a BenchmarkDotNet filter as the first positional argument when a focused run is enough, for example `.\Scripts\Run-PerfTests.ps1 "*Parser*"`.

The performance script builds `Tests/Pug.Perf/Pug.Perf.csproj` in Release and runs the generated `Pug.Perf.dll` with `dotnet`. It accepts an optional `-RunId` (a GUID by default), isolates builds and package caches under `.dotnet/perf-tests/<run-id>`, and writes BenchmarkDotNet output under `Artifacts/BenchmarkDotNet/<run-id>`. Existing run directories are rejected; other sessions and shared build outputs are preserved.

For performance-sensitive code changes, add or update focused benchmarks and run the narrowest useful filter. Report the filter used, the benchmark summary location, and the important timing/allocation results.
