# Independent Implementation Review

This guide supplements the [repository instructions](Repository.md).

## Scope

- Require independent implementation review only for substantive code changes outside the [Small-Change Exception](Validation.md#small-change-exception).
- Do not add a separate local or delegated simplification-review step for changes covered by that exception.
- Documentation-only changes and mechanical naming or formatting edits do not require this review.

## Reviewer and Timing

- Complete implementation, required test writing, and targeted checks before starting the review. Finish the review before declaring the changes complete.
- The coordinating agent must delegate the review to a fresh sub-agent without inherited conversation history (`fork_turns: "none"` when available).
- Use a reviewer who did not implement the change or its tests.
- Have the reviewer read applicable repository instructions.
- Let the reviewer inspect the final code and relevant callers independently. Do not pass the implementation conversation or steer it toward the author's preferred solution.

## Review Brief

Give the reviewer a compact brief containing:

- Intended behavior.
- Relevant contracts and constraints.
- Explicitly accepted tradeoffs.
- Repository and changed-file paths.
- The [shared base commit and task diff](Validation.md#working-tree-and-delegation).
- Available test and benchmark results.

## Review Focus

Review behavior, correctness, and simplification. Judge findings by their concrete impact and evidence.

- Preserve required behavior, correctness, ownership, concurrency, compatibility, and established performance guarantees.
- Respect explicitly accepted tradeoffs when evaluating alternatives.

### Behavior and Correctness

- Check the implementation against intended behavior, requirements, and relevant contracts.
- Identify missing, unnecessary, duplicated, or misplaced guards and validation. Establish which checks supported production paths and contracts actually require.
- Identify dead code, unreachable branches, and redundant operations. Establish reachability from production paths; missing test coverage alone is insufficient evidence.
- Check that tests assert the intended behavior and cover relevant regressions. Flag missing cases and assertions that merely mirror the implementation.

### Simplification

- Identify unnecessary abstractions or state to remove.
- Look for duplicated logic to consolidate.
- Look for control flow to simplify.
- Identify special cases or responsibility boundaries that add no value.
- When a private helper gains a flag or conditional output, trace what each caller passes and which operation it needs. If only one caller needs that operation, check whether the caller can own it. Verify where its prerequisites are already established.

Fewer lines alone are not evidence of a better design.

### Performance

Do a focused performance review only when the diff materially changes the work done on an established hot path. Apply the checks below in that case. Elsewhere, flag clear regressions you notice during the regular review.

- Look for performance regressions and avoidable costs in algorithms, data structures, repeated work, allocations, copying, and scaling.
- Distinguish costs required by a feature or guarantee from avoidable overhead.
- Consider performance improvements independently of whether they simplify the design. Explain any added complexity and why the expected benefit justifies it.
- Do not add complexity for speculative speedups. Propose the smallest useful measurement when a performance claim needs verification.
- Report material performance risks in proposed changes, including simplifications.

## Findings

- Require actionable findings with code locations, concrete alternatives, expected benefits, tradeoffs, and the smallest useful validation.
- Separate established facts from performance hypotheses. Do not claim unmeasured speedups.
- The reviewer must report findings without editing files or delegating further.
- Do not pursue speculative optimization or unrelated refactoring to manufacture review findings.

A review with no worthwhile findings is valid.

## Resolution and Completion

- The coordinating agent must evaluate each finding independently.
- Implement justified improvements within the authorized scope.
- Briefly explain rejected or deferred material findings.
- Follow existing test, benchmark, documentation, and formatting requirements for resulting changes.
- Have the reviewer check substantive revisions and the resolution of its findings. Repeat only where new changes or unresolved concerns justify another pass.
- Include the review outcome and any remaining limitations in the completion report.
- If required sub-agents are unavailable, perform an explicit local review and report that independent review could not be performed.
