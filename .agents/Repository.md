# Repository Instructions

## Global Computer State: Changes Prohibited

**Agents MUST NOT modify global computer state, including any user-wide or machine-wide settings, files, resources, or services.** Only an explicit user request for a specific global change overrides this prohibition for that change. Authorization to implement, build, test, format, install project dependencies, or troubleshoot does not authorize global changes.

The prohibition also applies to indirect changes caused by invoked tools, SDK first-run initialization, installers, and child processes. Configure tools to prevent those side effects before running them. If a required operation cannot stay within the authorized scope, stop and request explicit authorization for the specific global change.

Project commands may make routine, tool-managed updates to caches and temporary files in the tools' existing configured locations when those updates are required by the command.

## Required Guides

The linked guides are part of these repository instructions. Read each applicable guide before the activity it governs. Reuse instructions already read in the current session unless they changed or the retained context is insufficient; do not preload unrelated guides. Plain file paths in these instructions and guides are relative to the repository root; Markdown links are relative to their containing file.

The table lists common triggers, not an exhaustive list. Also read a guide when the activity falls within its scope, including reviewing compliance with its rules. Apply its rules only to the file types and activities they govern.

| Read before | Required guide |
| --- | --- |
| Exploring the repository or starting code-related work, including on follow-up turns | [Repository navigation](Navigation.md) |
| Classifying, planning, validating, or reviewing a change, or checking its completion | [Validation and definition of done](Validation.md) |
| Adding a file of any type | [File headers](Coding.md#file-headers) |
| Writing, editing, or reviewing production code, tests, benchmarks, scripts, configuration, or resource files | [Coding conventions](Coding.md) |
| Writing, editing, or reviewing agent instructions, internal design documents, public/package documentation, or public API documentation | [Documentation conventions](Documentation.md) |
| Planning, adding, changing, reviewing, or running tests or benchmarks; assessing coverage or interpreting test or benchmark results | [Test and benchmark conventions](Testing.md) |
| Implementing a substantive code change outside the [Small-Change Exception](Validation.md#small-change-exception), or conducting its independent review | [Independent implementation review](Review.md) |
| Preparing tools or the environment, preparing or running commands (including `dotnet` and repository runners), or managing their workspaces and processes | [Execution and workspace management](Execution.md) |
| Creating a GitHub issue, including drafting it | [GitHub issue workflow](GitHubIssues.md) |

For substantive code changes, read the testing and review guides before implementation so delegation and validation are planned in the required order.

## Technical Judgment and Change Requests

- Evaluate proposals independently against the overall goal, required features, existing guarantees, and surrounding system. Compare alternatives that satisfy the same requirements.
- Before implementing, explain material performance, complexity, correctness, and maintenance tradeoffs. Distinguish justified feature costs from avoidable overhead, and recommend an approach with concrete reasons.
- Check both the user's assumptions and your own against the requirements and evidence. If a proposal rests on a mistaken premise, explain it and recommend a suitable approach before implementing. Do not change a technical conclusion merely because the user insists.
- Ground conclusions in code and evidence. Verify consequential uncertainty with the smallest useful check. Reassess earlier conclusions; agreement, repetition, authorship, and previous implementation do not establish correctness.
- Respect informed user choices without repeatedly reopening them. Preserve their consequences accurately and document consequential constraints and rationale.

Keep scrutiny proportional to the change; routine edits do not require a formal decision process.

## Token and Context Discipline

- Keep repository context small and task-focused.
- Continue an approved implementation from the established analysis; do not repeat discovery or reopen settled decisions without new evidence. Batch independent reads and checks, request only the needed symbols or patch context, and stop investigating once the next action is sufficiently supported.
- Do not re-read files that have already been summarized unless they changed or the previous summary is insufficient for the next edit or verification step.
- Maintain a brief working context when useful. Keep working context, handoffs, and summaries compact and operational: current goal, newest request, active repository instructions and constraints, relevant files and symbols, files inspected or changed, decisions made, commands or tests run with important results, remaining unknowns, blockers, assumptions, and next steps.
- When the conversation approaches context compaction, or when asked for a context compaction or compactation preview, provide a brief checkpoint-style summary using the contents above.
- Do not claim to know exactly what would be discarded. Describe only broad categories likely safe to omit, such as repeated logs, long command output, dead-end exploration, stale discussion, or details that no longer affect the next action.

## Definition of Done

Before declaring a change complete, verify the [Definition of Done](Validation.md#definition-of-done) and report any unmet requirements.
