# Repository Navigation

This guide supplements the [repository instructions](Repository.md).

## Environment and Discovery

- Tool availability, shell choice, and preferred search commands are environment-specific. Follow any global, parent, or session instructions for local tool availability.
- Before inspecting files for a code-related task, state the smallest useful discovery plan: the symbols, files, or directories expected to matter, and the cheapest way to inspect them.
- For initial discovery, use the root `README.md` "Directory Structure" section and a root directory listing as the repository map, then inspect only paths relevant to the task. Reuse that map on follow-up turns; do not restart discovery or recursively scan the whole workspace.
- Use `.gitignore` and the repository README directory structure as the baseline for paths to avoid. Do not inspect generated, build, coverage, benchmark-output, IDE, or local environment files unless directly relevant. Examples include `bin/`, `obj/`, `TestResults/`, `BenchmarkDotNet.Artifacts/`, `.vs/`, `.idea/`, `.vscode/`, and generated coverage reports.
- If a broad search is necessary, scope it explicitly and exclude those paths unless directly relevant.
- For code and tests, prefer targeted discovery under the documented source, test, and helper paths.
- Keep command output concise: use narrow paths, exact patterns, filters, and output limits instead of dumping full files or full recursive search results. When command output is long, keep only the relevant error, failure, summary, or final 100-150 lines.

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
