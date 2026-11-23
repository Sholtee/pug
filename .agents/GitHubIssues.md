# GitHub Issue Workflow

## Draft and Submission

**Agents must never read GitHub secret values directly, including authentication tokens used by the submission script.**

1. When asked to create an issue, draft its body in Markdown under `Artifacts/github-issues`. Keep the title separate and name the affected behavior and problem or requested change.
2. Present the concise title and draft to the developer and wait for explicit acceptance before uploading anything to GitHub.
3. After acceptance, pass the title and draft file path to `Scripts/New-GitHubIssue.ps1` and return the issue link it prints. Include labels or assignees only when requested. Leave token setup and other GitHub tasks outside the submission.

## Issue Layout

Choose the layout that matches the issue's main purpose. Use `##` headings for the listed sections in the order shown. Include additional sections only when they have useful content. If required evidence is unavailable, state what is unknown or unverified.

- Write for someone who has not read the chat. Explain the problem, its impact, and the desired outcome with enough context to assess the issue independently.
- Use fenced code blocks for Pug templates, C# examples, commands, output, and errors. Keep reproductions minimal and include relevant inputs and invocation steps. Prefer searchable text to screenshots for code and logs.
- Distinguish observed facts, suspected causes, and proposed solutions. Link relevant issues, commits, or repository files using GitHub URLs. Omit template prompts.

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
