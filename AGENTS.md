# Repository Instructions

## Global Computer State: Changes Prohibited

**Agents MUST NOT modify global computer state, including any user-wide or machine-wide settings, files, resources, or services.** Only an explicit user request for a specific global change overrides this prohibition for that change. Authorization to implement, build, test, format, install project dependencies, or troubleshoot does not authorize global changes.

This prohibition includes persistent environment-variable settings such as `PATH`, registry entries, shell profiles, global Git/NuGet/SDK/tool configuration, globally installed software or tools, shared caches, certificates and trust stores, credentials, permissions, services, scheduled tasks, and network or firewall settings. This list is illustrative, not exhaustive.

The prohibition also applies to indirect changes caused by invoked tools, SDK first-run initialization, installers, and child processes. Configure tools to prevent those side effects before running them. If a required operation cannot stay within the authorized scope, stop and request explicit authorization for the specific global change.

Keep setup changes local to the task process and its children, and keep mutable tool state inside the repository's owned workspace or another explicitly authorized task workspace. Do not use `setx`, persistent `User`/`Machine` environment writes, registry edits, or global configuration commands for routine setup.

Before invoking `dotnet`, set these process-scoped safeguards in the environment inherited by every child process, including nested shells:

```powershell
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
```

Fresh `DOTNET_CLI_HOME` directories can trigger SDK first-run initialization. The safeguards prevent automatic persistent `PATH` updates and development-certificate generation; they do not replace checking for other global side effects. `DOTNET_SKIP_FIRST_TIME_EXPERIENCE` is not a substitute for these safeguards.

## Required Guides

The linked guides are part of these repository instructions. Read each applicable guide before the activity it governs. Reuse instructions already read in the current session unless they changed or the retained context is insufficient; do not preload unrelated guides. Plain file paths in these instructions and guides are relative to the repository root; Markdown links are relative to their containing file.

| Read before | Required guide |
| --- | --- |
| Editing production code, tests, benchmarks, or scripts | [Coding conventions](.agents/Coding.md) |
| Writing or editing internal design documents, public/package documentation, or public API documentation | [Documentation conventions](.agents/Documentation.md) |
| Planning test coverage for code changes, adding or changing tests, or assessing module coverage, including test-only tasks | [Test conventions](.agents/Testing.md) |
| Implementing a substantive code change outside the [Small-Change Exception](#small-change-exception), or conducting its independent review | [Independent implementation review](.agents/Review.md) |
| Planning or running build, test, performance, packaging, documentation-build, formatting, or workspace-cleanup workflows | [Validation and workspace management](.agents/Validation.md) |

For substantive code changes, read the testing and review guides before implementation so delegation and validation are planned in the required order.

## Environment and Discovery

Tool availability, shell choice, and preferred search commands are environment-specific. Follow any global, parent, or session instructions for local tool availability.

For initial discovery, use the root `README.md` "Directory Structure" section and a root directory listing as the repository map, then inspect only paths relevant to the task. Reuse that map on follow-up turns; do not restart discovery or recursively scan the whole workspace.

Use `.gitignore` as the baseline for generated and local environment paths to avoid. If a broad search is necessary, scope it explicitly and exclude generated, build, coverage, benchmark-output, IDE, and local environment paths unless directly relevant.

For code and tests, prefer targeted discovery under the documented source, test, and helper paths. Prefer concise command output: use narrow paths, exact patterns, and output limits instead of dumping full files or full recursive search results.

## Serena Workflow

At the start of every user turn, determine whether the request introduces code-related work. Repeat this check even when earlier turns in the same session were discussion, planning, documentation, or other non-code work.

Before searching, reading, diagnosing, or editing source code:

1. Discover Serena in the complete tool inventory, including deferred or lazy-loaded tools, if its availability is not already established in this environment. Reuse known tools; rediscover when availability changes. Do not print the complete tool schemas merely to establish availability.
2. If Serena is available and its instructions have not been read in the current session, call `initial_instructions`.
3. Activate the repository root if it is not already the confirmed active Serena project.
4. Use Serena for focused code navigation, symbol overviews, symbol reads, reference lookup, bug diagnosis, and symbol edits when it can answer cleanly.

Treat Serena as unavailable only after checking the complete tool inventory, or when its initialization or activation fails. In that case, continue with the approved environment-specific alternatives and mention the fallback.

Use shell reads such as `Get-Content` only for narrow patch context, exact diffs, non-code files, or command-oriented verification.

Serena is not required for simple documentation-only edits, direct command-output requests, or tasks clearly confined to non-code files.

## Technical Judgment and Change Requests

- Evaluate proposals independently against the overall goal, required features, existing guarantees, and surrounding system. Compare alternatives that satisfy the same requirements.
- Before implementing, explain material performance, complexity, correctness, and maintenance tradeoffs. Distinguish justified feature costs from avoidable overhead, and recommend an approach with concrete reasons.
- Check both the user's assumptions and your own against the requirements and evidence. If a proposal rests on a mistaken premise, explain it and recommend a suitable approach before implementing. Do not change a technical conclusion merely because the user insists.
- Ground conclusions in code and evidence. Verify consequential uncertainty with the smallest useful check. Reassess earlier conclusions; agreement, repetition, authorship, and previous implementation do not establish correctness.
- Respect informed user choices without repeatedly reopening them. Preserve their consequences accurately and document consequential constraints and rationale.

Keep scrutiny proportional to the change; routine edits do not require a formal decision process.

## Small-Change Exception

For small, localized, low-risk changes, the coordinating agent must design and implement tests locally. Do not delegate these activities. Simplification review is not required; do not add a separate local or delegated simplification-review step. Apply this exception when the change meets the following criteria:

- **Scope:** one localized concern within a component and its immediate callers, normally touching no more than two production logic files.
- **Size:** roughly 25 changed lines of production logic or fewer, excluding formatting, comments, and mechanical edits. This is a guideline, not proof of simplicity.
- **Design:** no new abstraction, shared state, dependency, or architectural redistribution of responsibilities between components.
- **Risk:** no changes to public contracts, concurrency, ownership, lifetime, cancellation guarantees, cache invalidation, security, or established performance guarantees.

Relocating an existing guard, updating its immediate callers, or changing failure handling for invalid internal input does not by itself constitute an architectural responsibility change. Supporting resource, generated-accessor, documentation, and localized test updates do not by themselves make the change substantive. The scope, design, and risk criteria still apply.

Assess the complete change, including related test work. For test-only tasks, assess the tested behavior and assertion changes against the same scope, design, risk, and testing criteria; the absence of production changes does not establish eligibility.

Before escalating beyond this exception, identify the concrete risk, design change, or unresolved correctness or coverage concern that warrants escalation. File count or a changed internal contract alone is insufficient. Apply the fresh-agent delegation requirements in the [testing](.agents/Testing.md) and [review](.agents/Review.md) guides only when that assessment places the change outside this exception. Reassess if the task grows; do not split a larger change into smaller edits to qualify.

## File Headers

When adding a new file, include the repository-standard file header for that file type from the start. Use an existing file of the same type as the template, preserving its copyright and license text and adapting any file-specific metadata. Do not omit headers from new source files, tests, benchmarks, or scripts, or defer adding them until later.

## Token and Context Discipline

Keep repository context small and task-focused.

Before inspecting files for a code-related task, state the smallest useful discovery plan: the symbols, files, or directories expected to matter, and the cheapest way to inspect them.

Continue an approved implementation from the established analysis; do not repeat discovery or reopen settled decisions without new evidence. Batch independent reads and checks, request only the needed symbols or patch context, and stop investigating once the next action is sufficiently supported.

Do not re-read files that have already been summarized unless they changed or the previous summary is insufficient for the next edit or verification step. Maintain a brief working context when useful:

- Relevant files and symbols
- Decisions already made
- Commands already run and important results
- Remaining unknowns

Avoid large command outputs. Use focused commands, filters, and output limits. Prefer targeted tests; broaden validation only for a concrete concern under [Validation Execution](.agents/Validation.md#validation-execution). When command output is long, keep only the relevant error, failure, summary, or final 100-150 lines.

Do not inspect generated, build, coverage, benchmark-output, IDE, or local environment files unless they are directly relevant to the task. Avoid paths such as `bin/`, `obj/`, `TestResults/`, `BenchmarkDotNet.Artifacts/`, `.vs/`, `.idea/`, `.vscode/`, and generated coverage reports. Use `.gitignore` and the repository README directory structure as the first guide for paths to avoid.

When preparing a handoff, context compaction preview, or summary, keep it compact and operational: current goal, newest request, active repository instructions and constraints, files inspected or changed, decisions made, commands or tests run with important results, blockers, assumptions, and next steps.

## GitHub Issue Workflow

When asked to create a GitHub issue, first write a Markdown draft under `Artifacts/github-issues` and make it clear enough for review.

Notify the developer that the draft is ready and wait for explicit acceptance before uploading anything to GitHub.

After acceptance, create the issue with `Scripts/New-GitHubIssue.ps1`, passing the issue title and draft file path. Pass labels or assignees only when requested. Do not perform token setup or extra GitHub tasks; return the issue link printed by the script.

## Context Compaction Preview

When the conversation approaches context compaction, or when asked for a context compaction or compactation preview, provide a brief checkpoint-style summary.

Include the current goal, newest request, active repository instructions and constraints, files inspected or changed, decisions made, commands or tests run with important results, blockers, assumptions, and next steps.

Do not claim to know exactly what would be discarded. For discarded context, describe only broad categories likely safe to omit, such as repeated logs, long command output, dead-end exploration, stale discussion, or details that no longer affect the next action.

## Definition of Done

Before considering a change complete, verify the items that apply:

- Every new file has the repository-standard header for its file type.
- Documentation is still accurate after every code or project-structure modification.
- Session-owned temporary build workspaces and helper files have been cleaned up according to [Build Workspace Isolation and Session Cleanup](.agents/Validation.md#build-workspace-isolation-and-session-cleanup), or retained paths and reasons are reported.
- The root `README.md` "Directory Structure" section is updated when directories are added, removed, renamed, or repurposed. Keep this tree focused on directories; do not enumerate individual files.
- Individual file additions, removals, or renames require a root `README.md` update only when existing README content references them or the documented repository organization changes.
- Public API additions or behavior changes include XML documentation updates on the affected public API, with useful examples and current `<exception>` entries for every exception the API can throw directly.
- Public API additions or behavior changes update only the affected package docs:
  - `Src/Pug/Doc/index.md`
  - `Src/Pug/HISTORY.md`
  - `Src/Pug/README.md`
- For C# changes, apply `dotnet format` to changed files after implementation and any required review changes are resolved. Choose its order relative to tests under [Validation Execution](.agents/Validation.md#validation-execution); a no-op or whitespace-only formatting pass does not invalidate passing tests. Use applicable formatting for other changed file types.
- Substantive code changes outside the [Small-Change Exception](#small-change-exception) have completed [Independent Implementation Review](.agents/Review.md), with findings resolved or explicitly justified and resulting changes verified. Small changes do not require simplification review.
- Test additions and changes satisfy [Test Conventions](.agents/Testing.md), including duplicate checks and fresh-agent authorship where required. Local authorship is required under the [Small-Change Exception](#small-change-exception).
- Code changes have relevant tests and coverage collected with `Scripts/Run-Tests.ps1`, following [Validation Execution](.agents/Validation.md#validation-execution) and the coverage scope in [Test Conventions](.agents/Testing.md). Report results and relevant remaining gaps. Completion does not require repeating passing checks or automatically running the full suite or every framework.
