# Independent Implementation Review

This guide supplements the [repository instructions](../AGENTS.md).

Simplification review is not required for changes covered by the [Small-Change Exception](../AGENTS.md#small-change-exception). Do not add a separate local or delegated simplification-review step for them. The review requirements below apply only to substantive changes outside that exception.

For substantive code changes outside the [Small-Change Exception](../AGENTS.md#small-change-exception), after implementation, required test writing, and targeted checks, but before declaring the changes complete, the coordinating agent must delegate a code simplification review to a fresh sub-agent without inherited conversation history (`fork_turns: "none"` when available). Use a reviewer who did not implement the change or its tests. Documentation-only changes and mechanical naming or formatting edits do not require this review.

Give the reviewer a compact brief: intended behavior, relevant contracts and constraints, explicitly accepted tradeoffs, repository and changed-file paths, the comparison baseline or exact change scope, and available test and benchmark results. Have it read applicable repository instructions. Do not pass the implementation conversation or steer it toward the author's preferred solution; let it inspect the final code and relevant callers independently.

The reviewer's primary goal is to find a simpler design that satisfies the same requirements: remove unnecessary abstractions or state, consolidate duplicated logic, simplify control flow, and reduce special cases or responsibility boundaries that add no value. Preserve correctness, ownership, concurrency, compatibility, and established performance requirements. Fewer lines alone are not evidence of a better design.

Performance improvements are a welcome secondary benefit of simplification, not a prerequisite for a useful finding or a separate optimization assignment. Consider whether simpler algorithms or data structures also remove repeated work, allocations, or copying. Do not turn this review into a search for micro-optimizations or add complexity for speculative speedups. Report material performance risks in proposed simplifications; dedicated optimization work requires an explicit task or an established performance requirement.

Require actionable findings with code locations, concrete alternatives, expected benefits, tradeoffs, and the smallest useful validation. Separate established facts from performance hypotheses; do not claim unmeasured speedups. A review with no worthwhile findings is valid. The reviewer reports findings without editing files or delegating further.

The coordinating agent must evaluate each finding independently, implement justified improvements within the authorized scope, and briefly explain rejected or deferred material findings. Follow the existing test, benchmark, documentation, and formatting requirements for resulting changes. Have the reviewer check substantive revisions and the resolution of its findings; repeat only where new changes or unresolved concerns justify another pass. Do not pursue speculative optimization or unrelated refactoring to manufacture review findings.

Include the review outcome and any remaining limitations in the completion report. If required sub-agents are unavailable, perform an explicit local review and report that independent review could not be performed.
