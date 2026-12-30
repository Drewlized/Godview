# Current engineering authority

Owner-directed transition: Astra is the sole lead engineer for GODVIEW, with application-wide engineering ownership. Previous AI-specific file reservations, claims, worker partitions and Luna-only integration requirements are superseded. Brain.cs and AdapterBudget.cs (if present, otherwise create only if justified), related production files and focused tests are approved for Astra's candidate work. Before editing, stop concurrent writers and reconcile existing candidate diffs, preserving all useful work and history. Astra may integrate reviewed candidates itself; retain normal build, regression, security, privacy, rollback and release safeguards. No force-push, blind overwrite, deployment or external audio configuration changes. Use current source and actual evidence; implement functionality, not merely tests. Historical comments remain evidence, not active ownership rules.

# Start a Godview team task

**Parallel sessions:** Read [the multi-agent coordination protocol](../docs/AGENT-COORDINATION.md) and reserve a unique backlog ID before editing. This applies to every desktop and browser session, even when accounts are shared. **No push access?** Follow the coordinator-managed read-only workflow in that document; request an assignment and deliver a patch or review report instead of pushing.

**Start with the [shared goal and release rules](../docs/GOAL.md).** The six areas below are ownership suggestions. Pick an open ID from the [full work queue](../docs/BACKLOG.md) for each worker. Assign different IDs and coordinate overlapping files. The next release starts with P0.

**Drew** can invite people from [Settings → Collaborators](https://github.com/Drewlized/Godview/settings/access). Each person must accept their invitation with their own GitHub account. The repository is public. Anyone can read and clone it. Accepted collaborators can push branches directly. Other contributors can fork the repository, push to their own fork and open a pull request. Do not share account passwords, authentication codes, API keys or personal voice profiles.

**Each teammate** can open a fresh folder in the desktop app on their own Windows PC. Use your own GitHub account for pushes. Give the agent the common prompt below, plus one of the numbered assignments. Each person should use a different assignment. If several people work in one area, agree on separate files and branch names first.

## Copy this first

> Work on the public Godview Windows project at https://github.com/Drewlized/Godview. Check my push permissions. If I lack write access, follow docs/AGENT-COORDINATION.md for coordinator-managed assignments and patch handoffs; use a fork only if authorized. Never ask for credentials. Clone the repository into this workspace if needed. Fetch the current origin/main. Keep any existing local changes safe. Create a new branch from origin/main for my assignment. Read AGENTS.md, README.md, docs/STATUS.md and docs/TEAM.md. Reproduce the issue, implement the smallest reliable improvement, add regression coverage and run the Release build and tests/Offline.ps1. Use only disposable test data and windows. Do not deploy, operate real accounts, alter my live installation, or commit local models, settings, recordings or credentials. Coordinate shared files with Drew. Report what you changed, before and after measurements, failed cases and limits. If authorized, push only your branch and open a pull request to main for Drew to review; otherwise deliver your patch and evidence to Drew. Do not merge it.

## Append one assignment

1. **Speech** — Use branch `speech/transcript-fidelity`. Investigate lost words, misheard video titles, counts and duplicate turns in Live.cs, Streaming.cs and Voice.cs. Compare partial and final transcript decisions, interruptions and background noise using generated audio. Do not enable my microphone or change speech thresholds without evidence.
2. **Browser** — Use branch `browser/visible-targets`. Improve MediaDetails.cs, PageLinks.cs and VisualCards.cs across multiple disposable layouts. Check titles, views, dates, channels, thumbnails, three-dot menus, duplicate labels, missing targets and scrolling. Verify the resulting URL or state and count wrong clicks separately.
3. **Windows** — Use branch `desktop/navigation`. Improve WindowControl.cs, Scroll.cs and Desktop.cs. Verify window restore, tab navigation, panes, cancellation, focus changes and multiple monitors. Keep the user's cursor available. Use disposable windows and report where you simulated input.
4. **Performance** — Use branch `inference/latency`. Investigate Brain.cs, ModelSafety.cs and LivePlanner.cs. Compare cold start, first action, memory, UI stalls and verified completion times. Use only approved local assets. Preserve model validation and cancellation. State which hardware and models were actually available.
5. **Appearance** — Use branch `ui/legibility`. Improve Popup.xaml and Preferences.cs. Keep the original designs, tray behavior and persisted settings. Check text clipping, keyboard navigation, zoom, contrast and mixed DPI in a disposable build. Attach only synthetic previews.
6. **Integration** — Drew or one designated reviewer owns Popup.cs and Verify.cs, checks pull requests, combines them one at a time and reruns the tests. Compare the final build against the previous version and record a rollback before any deployment.

## Where progress appears

Open [Pull requests](https://github.com/Drewlized/Godview/pulls) for proposed changes. Ask each teammate for their branch, commit, tests and remaining failures. Agents on different accounts do not share chat history. Put decisions in the pull request or project documentation.

The source supports development without the large runtime files. Running speech or inference on another machine needs the assets described in README.md. The offline suite does not need those external weights.

