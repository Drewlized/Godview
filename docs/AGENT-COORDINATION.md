# Multi-agent command center

Use this protocol from every desktop or browser session, regardless of ChatGPT account. Existing GOAL.md, BACKLOG.md, AGENTS.md and TEAM.md remain authoritative. GitHub is the shared state, not chat history.

## Claim before editing

1. Read START-HERE.md, AGENTS.md, GOAL.md, BACKLOG.md, STATUS.md and TEAM.md. Fetch current main. Inspect open issues and PRs for existing work, including older draft PR claims.
2. Choose an unclaimed highest-priority backlog ID. Identify expected files and check other claims and PRs for overlap. Use an opaque unique session ID (e.g. pc2-web- plus a random suffix), never an email.
3. For collaborators with git push access, reserve the ID by creating the unique remote branch `claims/P0-01` (substitute actual ID). From a fresh main commit, create a claim commit on a separate local branch containing a new file `docs/claims/P0-01.md` with session ID, UTC timestamp, expected files, work branch and status. Push using `git push --force-with-lease=refs/heads/claims/P0-01: origin HEAD:refs/heads/claims/P0-01`. The empty expected value requires the remote ref not to exist; do not retry with force or a nonempty lease. Verify the remote SHA equals your claim commit. If rejected, choose another task. Do not merge claim branches.
4. Create a separate work branch from current main, named `work/P0-01/<session-id>`. Open a draft PR as early as possible, with backlog ID, claim branch, scope and expected files. If unable to reserve a claim (including fork-only access), ask Drew to reserve and confirm ownership before editing. Do not assume a comment or draft PR alone is atomic.
5. Check overlapping paths again before edits; coordinate any overlap with the other owner. Popup.cs and Verify.cs require the designated integrator's approval. Use separate clones or worktrees, and never share a live desktop test session.

## Workers without push access

A single authorized coordinator (Drew or his designated GitHub-enabled session) handles reservations and publishing. Workers need no GitHub account to read this public repository. Do not share credentials or bypass workspace restrictions.

1. Worker reports its session ID, available tools, existing work and proposed backlog ID to Drew. Read-only research is allowed while waiting; no implementation until the coordinator confirms assignment.
2. Coordinator checks remote claim branches, open PRs and existing assignments, reserves the ID using the create-only protocol above on behalf of the worker, records expected paths and sends the worker its ID and baseline commit. No two workers receive the same ID. Coordinator may use an issue or draft PR as the public activity log, but not as the exclusive lock.
3. Worker clones or reads the exact baseline. If local coding tools exist, use a separate worktree and create local commits. Otherwise provide a review or proposed patch, explicitly untested. Do not pretend to have run Windows tests.
4. Worker exports a patch (for example git format-patch --stdout BASE..HEAD to a file, including all intended commits), or a precise review report. Include session ID, backlog ID, base SHA, changed paths, reproduction, test commands/results, limitations and next steps. Never include secrets, personal data, recordings or binaries. Transfer the file via an approved shared folder, USB or private file-sharing method; alternatively copy a small patch into the coordinator chat. Do not assume separate ChatGPT accounts can see one another's files.
5. Coordinator receives the actual patch, verifies provenance and scope, inspects for unsafe content, applies it to an isolated work branch (git am for format-patch), resolves conflicts with the worker, runs relevant tests, pushes and opens a PR. Record worker attribution using session ID, not private account details. Never blindly apply or merge a patch. If no patch or evidence is received, record blocked, not complete.
6. Worker sends milestone updates to Drew for relay to the activity log. Coordinator alone releases claims after completion or confirmed reassignment. No automatic synchronization is possible from a session with no write channel.

## Short startup instruction for every session

Read https://github.com/Drewlized/Godview/blob/main/docs/AGENT-COORDINATION.md and follow the workflow matching your actual permissions. Report your session ID, capabilities and existing work. If you cannot push, request an assignment from Drew and prepare a transferable patch or review report. Never stop merely because push access is missing; continue permitted read-only investigation while awaiting assignment.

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

Read START-HERE.md and docs/AGENT-COORDINATION.md in Drewlized/Godview. Register a unique session ID, inspect current claims and PRs, reserve a distinct backlog ID using the documented protocol, and work only on your own branch. Report evidence and blockers in your draft PR. If you cannot push or claim safely, follow Workers without push access; request a confirmed assignment before editing. Follow existing release, privacy and testing rules. Do not merge or deploy.

This protocol requires authorized repository access and participating agents to follow it. It does not launch disconnected sessions or enforce file locks automatically.

## Mandatory recovery and continuous progress

- At startup and before publication, verify actual authenticated GitHub identity, repository push capability, claim ownership and branch head. Repository collaborator permission alone does not prove the current connector can write.
- For transient failures, retry at most twice with backoff; for 401/403, inspect identity and available authorized connections, then recheck once after reconnection. Never bypass access controls, share credentials or repeatedly request invitations already granted.
- Preserve local commits and export a checkpoint at each meaningful milestone: patch, SHA-256 checksum, baseline, session ID, claimed paths, test evidence and remaining work. Keep sensitive material out of public logs.
- A publication or CI blocker blocks only that operation. Continue useful independent reproduction, regression tests, performance analysis, documentation or fixes within the confirmed assignment. Do not repeat completed work or invent activity when no useful work remains.
- If publishing remains blocked, deliver the actual checkpoint package to the designated coordinator using the existing approved transfer workflow. The coordinator verifies claim, baseline, scope, checksum and current remote head before publishing on behalf of the worker. Preserve attribution; never force-push or overwrite another worker. Record the PR and return it to the worker for review.
- Escalate once with exact sanitized error, attempted recovery, checkpoint location and one concrete required action. Keep status as implementation preserved / publication blocked until verified. Do not claim a second assignment without coordinator approval.
- Stop safely at genuine dependency, authorization or usage limits; resume from checkpoint when available. These instructions do not provide background execution or automatic cross-chat file transfer.
