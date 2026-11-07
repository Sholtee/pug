# GitHub Issue Workflow

This guide supplements the [repository instructions](Repository.md).

## Draft and Submission

When asked to create a GitHub issue, first write a Markdown draft under `Artifacts/github-issues` and make it clear enough for review.

Notify the developer that the draft is ready and wait for explicit acceptance before uploading anything to GitHub.

After acceptance, create the issue with `Scripts/New-GitHubIssue.ps1`, passing the issue title and draft file path. Pass labels or assignees only when requested. Do not perform token setup or extra GitHub tasks; return the issue link printed by the script.

## Issue Layout

Choose the layout that matches the issue's main purpose. Use `##` headings in the order below. Include the core sections; add optional sections only when they contain useful information. If required evidence is unavailable, state what is unknown or unverified instead of inventing it.

- Use a concise title naming the affected behavior and problem or requested change. Present the proposed title with the draft for review; keep the draft file as the issue body without a duplicate title.
- Write for someone who has not read the chat. Explain the problem, its impact, and the desired outcome with enough context to assess the issue independently.
- Use fenced code blocks for Pug templates, C# examples, commands, output, and errors. Keep reproductions minimal and include relevant inputs and invocation steps. Prefer searchable text to screenshots for code and logs.
- Distinguish observed facts, suspected causes, and proposed solutions. Link relevant issues, commits, or repository files using GitHub URLs; avoid local filesystem links. Omit empty sections and template prompts.

### Bug Reports

| Section | Content |
| --- | --- |
| Description | The failing behavior, affected scenario, and impact. |
| Reproduction steps | A minimal example and the steps needed to reproduce it. State whether the reproduction was verified. |
| Expected behavior | The intended result and the relevant contract when known. |
| Actual behavior | The observed result, including relevant output or exception details. |

### Feature and API Proposals

| Section | Content |
| --- | --- |
| Motivation | The unmet use case, current limitation, and value of the change. |
| Proposed change | The desired behavior and scope. For public API changes, include proposed C# declarations without implementation bodies, or state that the API shape remains open. |
| Usage example | A concrete Pug or C# example showing how the feature would be used and its result. |

### Performance Issues

| Section | Content |
| --- | --- |
| Description | The affected workload, performance problem, and practical impact. |
| Reproduction steps | The benchmark or workload, inputs, and command needed to repeat it. |
| Environment | Pug version or commit, .NET version, build configuration, OS, architecture, and relevant hardware. |
| Measurements | Observed timings, throughput, or allocations with units and a baseline when available. Include measurement conditions and relevant variability; label unmeasured concerns explicitly. |
