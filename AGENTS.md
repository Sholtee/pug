# Repository Instructions

## Environment and Discovery

Tool availability, shell choice, and preferred search commands are environment-specific. Follow any global, parent, or session instructions for local tool availability.

Do not begin by recursively scanning the whole workspace. Use the root `README.md` "Directory Structure" section and a root directory listing as the repository map, then inspect only paths relevant to the task.

Use `.gitignore` as the baseline for generated and local environment paths to avoid. If a broad search is necessary, scope it explicitly and exclude generated, build, coverage, benchmark-output, IDE, and local environment paths unless directly relevant.

For code and tests, prefer targeted discovery under the documented source, test, and helper paths. Prefer concise command output: use narrow paths, exact patterns, and output limits instead of dumping full files or full recursive search results.

## Serena Workflow

At the start of every user turn, determine whether the request introduces code-related work. Repeat this check even when earlier turns in the same session were discussion, planning, documentation, or other non-code work.

Before searching, reading, diagnosing, or editing source code:

1. Inspect the complete tool inventory for Serena, including deferred or lazy-loaded tools. Do not conclude that Serena is unavailable merely because it is absent from the initially displayed tool definitions.
2. If Serena is available and its instructions have not been read in the current session, call `initial_instructions`.
3. Activate the repository root as the Serena project.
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

For small, localized, low-risk changes, the coordinating agent owns test design, test implementation, and simplification review. Do not spawn sub-agents solely for these activities when the change meets the following criteria:

- **Scope:** one localized concern within one component, normally touching no more than two production files.
- **Size:** roughly 25 changed lines of production logic or fewer, excluding formatting, comments, and mechanical edits. This is a guideline, not proof of simplicity.
- **Design:** no new abstraction, shared state, dependency, or change to responsibilities between components.
- **Risk:** no changes to public contracts, concurrency, ownership, lifetime, cancellation guarantees, cache invalidation, security, or established performance guarantees.

Assess the complete change, including related test work. For test-only tasks, assess the tested behavior and assertion changes against the same scope, design, risk, and testing criteria; the absence of production changes does not establish eligibility.

Apply the fresh-agent delegation requirements below when the change exceeds this scope, introduces consequential design choices, or leaves material uncertainty about correctness or test coverage. Reassess if the task grows; do not split a larger change into smaller edits to qualify.

## Independent Implementation Review

For substantive code changes outside the [Small-Change Exception](#small-change-exception), after implementation, required test writing, and targeted checks, but before declaring the changes complete, the coordinating agent must delegate a code simplification review to a fresh sub-agent without inherited conversation history (`fork_turns: "none"` when available). Use a reviewer who did not implement the change or its tests. Documentation-only changes and mechanical naming or formatting edits do not require this review.

Give the reviewer a compact brief: intended behavior, relevant contracts and constraints, explicitly accepted tradeoffs, repository and changed-file paths, the comparison baseline or exact change scope, and available test and benchmark results. Have it read applicable repository instructions. Do not pass the implementation conversation or steer it toward the author's preferred solution; let it inspect the final code and relevant callers independently.

The reviewer's primary goal is to find a simpler design that satisfies the same requirements: remove unnecessary abstractions or state, consolidate duplicated logic, simplify control flow, and reduce special cases or responsibility boundaries that add no value. Preserve correctness, ownership, concurrency, compatibility, and established performance requirements. Fewer lines alone are not evidence of a better design.

Performance improvements are a welcome secondary benefit of simplification, not a prerequisite for a useful finding or a separate optimization assignment. Consider whether simpler algorithms or data structures also remove repeated work, allocations, or copying. Do not turn this review into a search for micro-optimizations or add complexity for speculative speedups. Report material performance risks in proposed simplifications; dedicated optimization work requires an explicit task or an established performance requirement.

Require actionable findings with code locations, concrete alternatives, expected benefits, tradeoffs, and the smallest useful validation. Separate established facts from performance hypotheses; do not claim unmeasured speedups. A review with no worthwhile findings is valid. The reviewer reports findings without editing files or delegating further.

The coordinating agent must evaluate each finding independently, implement justified improvements within the authorized scope, and briefly explain rejected or deferred material findings. Follow the existing test, benchmark, documentation, and formatting requirements for resulting changes. Have the reviewer check substantive revisions and the resolution of its findings; repeat only where new changes or unresolved concerns justify another pass. Do not pursue speculative optimization or unrelated refactoring to manufacture review findings.

Include the review outcome and any remaining limitations in the completion report. If required sub-agents are unavailable, perform an explicit local review and report that independent review could not be performed.

## Design Documentation

Keep `Design.md` files concise and independent of implementation details. They must accurately describe the existing design and be understandable without reading the source code.

Judge conciseness by relevance and repetition. Remove detail that does not advance understanding; retain enough explanation for a reader to follow how the design works without consulting the implementation.

The core content is:

1. **General module description:** the problem solved, purpose, scope, and place in the system.
2. **Key components table:** component names and concise purposes. Include only components needed to understand the design.
3. **Workflow diagram:** the main data flow, participating components, major stages, and significant branches.
4. **Workflow explanation:** inputs and their meaning, operations performed on the data, outputs and their consumers, important ordering, and responsibility handoffs.

Explain the operating model: how the key abstractions cooperate to perform the module's work. A component inventory and a sequence of stage names are insufficient.

Preserve explanatory detail. Include important state distinctions, interaction contracts, and conceptual transformations when they are necessary to understand the design. Keep their implementation algorithms in source documentation.

Add brief information from these general categories only where it materially explains the design:

- **State, ownership, and lifetime:** per-operation and shared state, mutability, resource ownership, and how long resources and results remain valid.
- **Contracts and constraints:** preconditions, guarantees, responsibility boundaries, and rules collaborators and future changes must preserve, including relevant concurrency, invalidation, failure, and cancellation guarantees.
- **Design decisions and rationale:** known reasons for significant boundaries or approaches, accepted tradeoffs, and resulting limitations. Do not invent rationale from the current implementation.

Use headings suited to the module. The general categories are coverage criteria, not a required section structure. Integrate relevant points into the core content or use module-specific sections to explain the concepts that organize the design. Subjects such as caching or source mapping are not required in every document. Omit empty or repetitive sections.

Include detailed feature semantics only when necessary to explain the architecture. Keep full user-facing behavior and configuration reference in public documentation, and internal behavioral details in source documentation.

Exclude reference catalogues, exhaustive class/member/node/rule inventories, option/default lists, diagnostic ID and exception catalogues, examples, and standalone supporting-reference or further-reading sections. Component names may link directly to their source.

Keep implementation mechanics, internal representations, algorithms, helper-call sequences, optimization details, and generated-code details in source documentation. Describe the architectural guarantee and any known rationale without narrating how method bodies implement it.

Keep each detailed contract with its owning module. Elsewhere, summarize the local responsibility without repeating the full contract. Do not repeat the same explanation in the component overview, workflow, and additional sections.

## Public Documentation

Write public documentation, especially `Src/Pug/Doc/*.md`, from the library user's perspective: what a feature does, when to use it, how to configure it, and which observable behaviors or limitations matter. Prefer practical examples and plain language.

Include technical details only when they help users write templates, integrate the library, make a usage decision, or troubleshoot a problem. Omit internal representations, compiler phases, generated-code structure, and implementation rationale when they do not affect usage. Document relevant architectural responsibilities, relationships, constraints, and design rationale in internal `Design.md` files under the Design Documentation contract above; keep implementation mechanics in source documentation.

## File Headers

When adding a new file, include the repository-standard file header for that file type from the start. Use an existing file of the same type as the template, preserving its copyright and license text and adapting any file-specific metadata. Do not omit headers from new source files, tests, benchmarks, or scripts, or defer adding them until later.

## Internal Code Conventions

For internal types and helpers, do not add general input validation or defensive null checks unless the code path explicitly requires it. Internal callers are expected to honor method preconditions; keep hot paths lean.

Remove unused `using` directives. `IDE0005` is enforced as a build error.

Keep exception messages concise. Store exception message text in `Src/Pug/Properties/Resources.resx` and access it through the generated `Resources` properties; do not embed user-visible exception strings in code.

Place `CancellationToken` parameters last in method, constructor, and delegate declarations. No other parameter, including optional parameters, may follow a cancellation token.

Place all `out` parameters after other input parameters, except that a `CancellationToken` parameter must still be last.

Keep parameter lists in method and constructor declarations on one line when they contain fewer than five parameters. Break a declaration's parameter list across multiple lines only when it contains five or more parameters.

Keep short method invocations on one line. When an invocation's argument list is split across multiple lines, place the opening parenthesis on its own line immediately after the invoked expression, place each argument on its own line indented one level, and place the closing parenthesis on its own line aligned with the opening parenthesis.

For example:

```csharp
Assert.That
(
    actual,
    Is.EqualTo(expected)
);
```

Use primary constructors where possible.

Use these member naming conventions:

- Non-public constants, including constant fields and method-local constants, use `c_camelCase`; public constants use `PascalCase` as part of the public API.
- Private and internal static fields use `s_camelCase`.
- Private and internal instance fields use `_camelCase`.

Non-constant local variables use `camelCase`. Keep constants at the narrowest useful scope: place a constant in a method when only that method uses it, and promote it to a type-level constant when multiple members use it, derived types share it, or it represents a type-level concept. Avoid public fields; expose state through properties where appropriate. Protected and public non-constant fields, when unavoidable, use `PascalCase`.

Keep fields and local variables in a single declaration when their type and modifiers allow them to be declared together; do not spread them across separate declarations. When the declaration spans multiple lines, place the type and modifiers on the first line and list one variable per subsequent line.

Order members within a type from private implementation details toward the inherited and public surface:

1. Private constants.
2. Private fields, with static fields before instance fields.
3. Private static methods and properties.
4. Private instance methods and properties.
5. Protected members, with constructors first.
6. Public members, with constructors first.

Place other member kinds, such as nested types and delegates, with the matching accessibility group. When any private implementation is substantial (roughly more than 15-20 lines), wrap the private section in a `#region Private` block.

## Test Conventions

Prefer `TestedMethod_ShouldExpectedBehavior` for test method names so the exercised API and expected result are explicit. When the behavior is not owned by one method, use `Feature_ShouldExpectedBehavior` instead. Keep exactly one `Should` as the separator, use the fixture name for shared subject context, and omit redundant setup details and implementation steps; do not shorten names at the expense of clarity.

When a test's behavior is not straightforward from its name, add a concise comment directly above the test, before its attributes. Explain the scenario, expected behavior, and any non-obvious relationship between the setup and assertions so a reader can understand the test's purpose without tracing the implementation. Keep the name clear; use the comment for context that does not fit naturally in the name, and avoid merely restating the name or narrating the test code.

Each test case must verify one behavior. Treat `And` or `Or` in a test name as a prompt to check for independently meaningful behaviors and split those into separate cases. Keep a combined name only when the relationship itself is the behavior under test. Use parameterized cases when inputs vary but the behavior and assertion structure are the same. Multiple assertions are acceptable when they jointly verify that same behavior; use `Assert.Multiple` when it provides clearer diagnostics.

Use Moq for test doubles, including delegates and other mockable collaborators. Configure behavior through setups and express interaction expectations with argument matchers and verification. Do not reproduce capabilities Moq provides with local delegates, captured flags, counters, argument lists, or hand-written stubs or spies. Use Moq callbacks with captured state only when necessary to model a side effect that setups and verification cannot express clearly. Simple stateless callbacks used only as input data do not require mocking.

Before adding a test, inspect the related fixtures, parameterized cases, and assertions for existing coverage of the intended behavior. Search by the exercised API, scenario, and expected outcome, not only by test name. Reuse or extend an existing case when it already owns the behavior; split an overly broad test when necessary. Add a separate test only for a distinct behavior, boundary, regression, or responsibility at another test level.

Establish expected behavior from the relevant contracts and existing tests before spreading a scenario across parameterized cases or test levels. Resolve uncertain premises with the smallest focused check. Observed output is evidence to investigate, not automatically the expected result; do not weaken assertions merely to match the implementation.

When adding tests or materially changing their assertions outside the [Small-Change Exception](#small-change-exception), the coordinating agent must delegate test design and implementation to a fresh sub-agent without inherited conversation history (`fork_turns: "none"` when available). For code changes requiring delegation, finish the production-code modification before spawning this sub-agent; do not start test design or test writing ahead of or in parallel with implementation. Existing tests may be inspected and run during implementation. For test-only tasks requiring delegation, delegate directly without a production-code prerequisite.

Provide the intended behavior, relevant contracts and constraints, repository and file paths, and the completed change scope. Have the sub-agent independently inspect existing tests and identify missing cases; do not prescribe the implementation session's case list or treat the implementation as the specification. The assigned sub-agent performs this work directly without delegating it again. The coordinating agent remains responsible for reviewing, integrating, and verifying the tests, including fixing production defects they reveal. If required sub-agents are unavailable, perform the same checks locally and report the limitation. Routine naming or formatting edits do not require delegation.

The agent responsible for test implementation must compile and run the new or changed tests before handing them back. Resolve compilation errors and incorrect assertions in the tests locally; report suspected production defects without changing the expected contract. Include the exact commands, results, code state tested, and workspace ownership and cleanup status in the handoff. If execution is blocked, report the blocker and explicitly mark the tests unverified. The coordinating agent may rely on passing results when the relevant code and environment have not changed, while still completing any additional coverage, framework, or final-suite checks required by the task.

Place tests in the fixtures responsible for the affected module or behavior. For each new or changed module, run its related fixture or fixture group in isolation and inspect production line and branch coverage for that module. New and changed behavior must be asserted by those fixtures; incidental execution by unrelated fixtures or high full-suite coverage is insufficient. Use uncovered paths to find missing cases, and inspect assertions because execution coverage alone does not establish correctness. Report remaining gaps and justify intentional exclusions; do not add assertion-free or implementation-mirroring tests merely to improve coverage numbers.

## Validation Execution

Use this order for code changes: complete implementation and test migration, run focused checks, resolve independent review findings, run formatting, then perform required final validation. Do not start the full suite while implementation or review changes are still expected. After a revision, repeat only checks affected by that revision; repeat broader validation when its results could have been invalidated.

Before an expensive validation workflow, check the prerequisites it actually needs with cheap commands. Verify executable resolution and required environment settings in the same child-process environment used by the runner; locating an executable in the parent shell alone is insufficient. Keep setup changes local to the process or owned workspace and avoid modifying persistent user settings.

Classify failures as environment/setup, compilation, assertions, or timeout failures. Before retrying, identify the cause and verify the proposed correction with the smallest useful check. Do not repeat an unchanged command after a deterministic failure. When a build succeeds, collect failures from independent targeted groups before starting another correction cycle, unless an earlier failure makes later results unreliable. Once checks pass, do not repeat them without a relevant change or unresolved concern.

Prefer repository scripts and documented runner options. Create temporary orchestration only when a required capability is missing, and keep it limited to that capability. Do not shadow executables or rewrite command forwarding to adjust logging. Follow [Build Workspace Isolation and Session Cleanup](#build-workspace-isolation-and-session-cleanup) when reusing or handing off a validation workspace.

## Token and Context Discipline

Keep repository context small and task-focused.

Before inspecting files for a code-related task, state the smallest useful discovery plan: the symbols, files, or directories expected to matter, and the cheapest way to inspect them.

Do not re-read files that have already been summarized unless the previous summary is insufficient for the next edit or verification step. Maintain a brief working context when useful:

- Relevant files and symbols
- Decisions already made
- Commands already run and important results
- Remaining unknowns

Avoid large command outputs. Use focused commands, filters, and output limits. Prefer targeted tests over full test suites until the change is ready for final verification. When command output is long, keep only the relevant error, failure, summary, or final 100-150 lines.

Do not inspect generated, build, coverage, benchmark-output, IDE, or local environment files unless they are directly relevant to the task. Avoid paths such as `bin/`, `obj/`, `TestResults/`, `BenchmarkDotNet.Artifacts/`, `.vs/`, `.idea/`, `.vscode/`, and generated coverage reports. Use `.gitignore` and the repository README directory structure as the first guide for paths to avoid.

When preparing a handoff, context compaction preview, or summary, keep it compact and operational: current goal, newest request, active repository instructions and constraints, files inspected or changed, decisions made, commands or tests run with important results, blockers, assumptions, and next steps.

## GitHub Issue Workflow

When asked to create a GitHub issue, first write a Markdown draft under `Artifacts/github-issues` and make it clear enough for review.

Notify the developer that the draft is ready and wait for explicit acceptance before uploading anything to GitHub.

After acceptance, create the issue with `Scripts/New-GitHubIssue.ps1`, passing the issue title and draft file path. Pass labels or assignees only when requested. Do not perform token setup or extra GitHub tasks; return the issue link printed by the script.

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

Configure genuine progress output through supported runner options when a long-running command may otherwise remain silent. Verify logging changes with a cheap invocation before a full run. Do not generate artificial heartbeat output to keep the watchdog alive. After a silence timeout, distinguish a stalled process from a quiet operation before choosing a retry; do not blindly rerun the same command.

After each run, check the monitor's `Child process IDs:` list. If it contains any children still running, confirm they belong to the run, terminate them and their descendants with `Kill($true)`, and verify they exited before removing the run's workspace. An empty list requires no child cleanup. Report any processes terminated manually or cleanup failures.

## Performance Testing Workflow

When asked to performance test, benchmark, compare throughput, or investigate allocations, use the BenchmarkDotNet harness in `Tests/Pug.Perf`.

Place new performance tests in `Tests/Pug.Perf`. Follow the existing benchmark style: keep each benchmark class focused on the behavior being measured, name benchmark classes with the `Benchmarks` suffix, and include baseline/comparison cases when investigating a regression or alternative implementation.

Run performance tests with `Scripts/Run-PerfTests.ps1`. Pass a BenchmarkDotNet filter as the first positional argument when a focused run is enough, for example `.\Scripts\Run-PerfTests.ps1 "*Parser*"`.

The performance script builds `Tests/Pug.Perf/Pug.Perf.csproj` in Release and runs the generated `Pug.Perf.dll` with `dotnet`. It accepts an optional `-RunId` (a GUID by default), isolates builds and package caches under `.dotnet/perf-tests/<run-id>`, and writes BenchmarkDotNet output under `Artifacts/BenchmarkDotNet/<run-id>`. Existing run directories are rejected; other sessions and shared build outputs are preserved.

For performance-sensitive code changes, add or update focused benchmarks and run the narrowest useful filter. Report the filter used, the benchmark summary location, and the important timing/allocation results.

## Context Compaction Preview

When the conversation approaches context compaction, or when asked for a context compaction or compactation preview, provide a brief checkpoint-style summary.

Include the current goal, newest request, active repository instructions and constraints, files inspected or changed, decisions made, commands or tests run with important results, blockers, assumptions, and next steps.

Do not claim to know exactly what would be discarded. For discarded context, describe only broad categories likely safe to omit, such as repeated logs, long command output, dead-end exploration, stale discussion, or details that no longer affect the next action.

## Definition of Done

Before considering a change complete, verify the items that apply:

- Every new file has the repository-standard header for its file type.
- Documentation is still accurate after every code or project-structure modification.
- Session-owned temporary build workspaces and helper files have been cleaned up according to [Build Workspace Isolation and Session Cleanup](#build-workspace-isolation-and-session-cleanup), or retained paths and reasons are reported.
- The root `README.md` "Directory Structure" section is updated when directories are added, removed, renamed, or repurposed. Keep this tree focused on directories; do not enumerate individual files.
- Individual file additions, removals, or renames require a root `README.md` update only when existing README content references them or the documented repository organization changes.
- Public API additions or behavior changes include XML documentation updates on the affected public API, with useful examples and current `<exception>` entries for every exception the API can throw directly.
- Public API additions or behavior changes update only the affected package docs:
  - `Src/Pug/Doc/index.md`
  - `Src/Pug/HISTORY.md`
  - `Src/Pug/README.md`
- After implementation and review changes are resolved, run `dotnet format` before final validation, following [Validation Execution](#validation-execution).
- Substantive code changes have completed `Independent Implementation Review`, or an explicit local simplification review under the `Small-Change Exception`, with findings resolved or explicitly justified and resulting changes verified.
- Test additions and changes satisfy `Test Conventions`, including duplicate checks and fresh-agent authorship where required. Local authorship is permitted under the `Small-Change Exception`. Verify affected modules through their owning fixtures and report isolated coverage results and remaining gaps.
- Code changes have relevant tests run. Use the narrowest useful test command during development. Before final completion, use `Scripts/Run-Tests.ps1` for the normal test and coverage measurement flow when the change is broad enough to affect package behavior, public API behavior, or coverage expectations.
