# Godview development

**Parallel sessions:** Read [the multi-agent coordination protocol](docs/AGENT-COORDINATION.md) and reserve a unique backlog ID before editing. This applies to every desktop and browser session, even when accounts are shared. **No push access?** Follow the coordinator-managed read-only workflow in that document; request an assignment and deliver a patch or review report instead of pushing.

**Standing goal for every agent** — Drew can speak naturally while working, watch Godview operate the intended app on the intended display, correct it mid-task, and trust its report of the result. Follow [the release rules](docs/GOAL.md) and [the work queue](docs/BACKLOG.md) on every assignment. These take precedence over examples in older project notes.

Before editing, name a work ID, its observable outcome and its failure case. Reproduce on the current branch, fix the underlying path, rerun, and test a different layout or phrasing. Continue through feasible failures. If blocked, preserve a reproducible case, record the missing dependency, and move to independent work within your assignment. Never label a feature complete from a build, parser test, mock, acknowledgement or model answer alone.

Read README.md and docs/STATUS.md first. Keep work on a dedicated branch. Coordinate ownership of Popup.cs and Verify.cs with the integrator. Preserve the technical IDs used by existing installations. Keep model processing local unless a task explicitly authorizes a different provider.

Build the Release target and run tests/Offline.ps1. A successful build is only the first check. For UI changes, use an isolated test account or private desktop and verify the actual resulting state. Validate that uncertain matches do not click. Do not interact with live accounts or publish user-specific data. In the pull request include reproduction steps, affected files, before and after results, and known limits.
