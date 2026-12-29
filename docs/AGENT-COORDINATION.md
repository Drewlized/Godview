# Multi-agent command center

Use this protocol from every desktop or browser session, regardless of ChatGPT account. Existing GOAL.md, BACKLOG.md, AGENTS.md and TEAM.md remain authoritative. GitHub is the shared state, not chat history.

## Claim before editing

1. Read START-HERE.md, AGENTS.md, GOAL.md, BACKLOG.md, STATUS.md and TEAM.md. Fetch current main. Inspect open issues and PRs for existing work, including older draft PR claims.
2. Choose an unclaimed highest-priority backlog ID. Identify expected files and check other claims and PRs for overlap. Use an opaque unique session ID (e.g. pc2-web- plus a random suffix), never an email.
3. For collaborators with git push access, reserve the ID by creating the unique remote branch `claims/P0-01` (substitute actual ID). From a fresh main commit, create a claim commit on a separate local branch containing a new file `docs/claims/P0-01.md` with session ID, UTC timestamp, expected files, work branch and status. Push using `git push --force-with-lease=refs/heads/claims/P0-01: origin HEAD:refs/heads/claims/P0-01`. The empty expected value requires the remote ref not to exist; do not retry with force or a nonempty lease. Verify the remote SHA equals your claim commit. If rejected, choose another task. Do not merge claim branches.
4. Create a separate work branch from current main, named `work/P0-01/<session-id>`. Open a draft PR as early as possible, with backlog ID, claim branch, scope and expected files. If unable to reserve a claim (including fork-only access), ask Drew to reserve and confirm ownership before editing. Do not assume a comment or draft PR alone is atomic.
5. Check overlapping paths again before edits; coordinate any overlap with the other owner. Popup.cs and Verify.cs require the designated integrator's approval. Use separate clones or worktrees, and never share a live desktop test session.

## Progress and handoff

Use the draft PR as the durable activity log. Post updates at meaningful milestones and at least hourly while active: UTC time, session ID, status, files, commit, tests, blockers and next step. Statuses: claimed, reproduced, fixing, isolated verification, review ready, blocked, integrated. Record failed tests honestly. A stale update (over two hours) is a signal for Drew to investigate, not permission to steal a claim. Only Drew or the designated coordinator may release or reassign a claim after confirming the old worker stopped; preserve its branch and evidence first. Do not delete another agent's branch. Never put credentials, personal data, recordings or live account details in public GitHub.

## Integration

Run the Release build and tests/Offline.ps1 plus the acceptance tests in BACKLOG.md. Push only your work branch; mark the PR ready with evidence and limitations. Drew or the designated reviewer checks overlapping changes, CI, and integrates one PR at a time, then reruns the relevant tests. Release the claim only after the coordinator records completion or reassignment. No autonomous merge or deployment. A claim prevents duplicate IDs, not all overlapping files; overlap checks and reviewer approval remain necessary.

## Shared dashboard

- Backlog: https://github.com/Drewlized/Godview/blob/main/docs/BACKLOG.md
- Active claims: https://github.com/Drewlized/Godview/branches
- Progress and handoffs: https://github.com/Drewlized/Godview/pulls
- Blockers and decisions: https://github.com/Drewlized/Godview/issues

## Universal startup prompt

Read START-HERE.md and docs/AGENT-COORDINATION.md in Drewlized/Godview. Register a unique session ID, inspect current claims and PRs, reserve a distinct backlog ID using the documented protocol, and work only on your own branch. Report evidence and blockers in your draft PR. If you cannot access GitHub or claim safely, stop before editing and request coordination. Follow existing release, privacy and testing rules. Do not merge or deploy.

This protocol requires authorized repository access and participating agents to follow it. It does not launch disconnected sessions or enforce file locks automatically.
