# Repository Instructions

At the start of any task that changes files, run `git status --short` to identify staged changes, unstaged changes, and untracked files. Before editing a file that already has changes, inspect those changes and preserve them as you make the requested edit.

## Required Guides

Read each applicable guide before performing or reviewing the work it governs. Apply each rule to the file types and activities within its scope. The table lists common triggers.

Plain file paths are relative to the repository root. Markdown links are relative to the file containing them.

| Read before | Required guide |
| --- | --- |
| Exploring the repository or starting code-related work, including on follow-up turns | [Repository navigation](#repository-navigation) |
| Starting a change, delegating or conducting its review, or verifying completion | [Change workflow](ChangeWorkflow.md) |
| Adding a file of any type | [File headers](Coding.md#file-headers) |
| Writing, editing, or reviewing production code, tests, benchmarks, scripts, configuration, or resource files | [Coding conventions](Coding.md) |
| Writing or reviewing agent instructions, design documents, public or package documentation, or public API documentation | [Documentation conventions](Documentation.md) |
| Planning, adding, changing, reviewing, or running tests or benchmarks; assessing coverage or interpreting test or benchmark results | [Test and benchmark conventions](Testing.md) |
| Preparing tools or the environment, preparing or running commands (including `dotnet` and repository runners), or managing their workspaces and processes | [Execution and workspace management](Execution.md) |
| Creating a GitHub issue, including drafting it | [GitHub issue workflow](GitHubIssues.md) |

## Repository Navigation

- Follow the environment's tool and shell instructions. Check tool availability without printing full schemas.
- Before inspecting files for a code-related task, state which symbols or paths matter and the cheapest way to inspect them.
- For initial discovery, use the [directory structure](../README.md#directory-structure) and a root directory listing. Limit further searches to relevant source, test, helper, or documentation paths.
- Use `.gitignore` and the directory structure to exclude generated files, build and benchmark outputs, coverage reports, IDE state, and local environment files from searches unless directly relevant.
- Filter command output to the relevant match, error, or summary. When a command produces a long log, retain the relevant lines or the final 100–150 lines.

## Technical Judgment

- Evaluate proposals and assumptions, including your own, against the goal, required behavior, existing guarantees, and evidence. Resolve consequential uncertainty with the smallest useful check.
- Before implementing, explain any mistaken premise and compare viable alternatives when the choice materially affects performance, complexity, correctness, or maintenance. Give reasons for your recommendation, including which costs the requirements justify. Keep the analysis proportional to the change.
- Respect informed user choices and document consequential constraints and rationale. Revisit a decision when new evidence warrants it.

## Token Discipline

- Reuse session context, including guides, repository discovery, and approved analysis. Re-read when files change or the retained information is insufficient for the next action.
- Batch independent reads and checks. Request only the symbols or patch context needed to proceed.
