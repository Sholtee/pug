# Repository Navigation

This guide supplements the [repository instructions](Repository.md).

## Environment and Discovery

- Tool availability, shell choice, and preferred search commands are environment-specific. Follow any global, parent, or session instructions for local tool availability.
- Do not print complete tool schemas merely to establish tool availability.
- Before inspecting files for a code-related task, state the smallest useful discovery plan: the symbols, files, or directories expected to matter, and the cheapest way to inspect them.
- For initial discovery, use the root `README.md` "Directory Structure" section and a root directory listing as the repository map, then inspect only paths relevant to the task. Reuse that map on follow-up turns; do not restart discovery or recursively scan the whole workspace.
- Use `.gitignore` and the repository README directory structure as the baseline for paths to avoid. Do not inspect generated, build, coverage, benchmark-output, IDE, or local environment files unless directly relevant. Examples include `bin/`, `obj/`, `TestResults/`, `BenchmarkDotNet.Artifacts/`, `.vs/`, `.idea/`, `.vscode/`, and generated coverage reports.
- If a broad search is necessary, scope it explicitly and exclude those paths unless directly relevant.
- For code and tests, prefer targeted discovery under the documented source, test, and helper paths.
- Keep command output concise: use narrow paths, exact patterns, filters, and output limits instead of dumping full files or full recursive search results. When command output is long, keep only the relevant error, failure, summary, or final 100-150 lines.
