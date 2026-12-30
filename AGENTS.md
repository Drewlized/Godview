# Godview development

These instructions apply to the entire repository. Work is organized by the product roadmap and evidence. Every contributor can use the same source, documentation and verification guidance.

## Start and finish each task

1. Read [the roadmap](docs/ROADMAP.md), [goal](docs/GOAL.md), [backlog](docs/BACKLOG.md) and [status](docs/STATUS.md). Check the relevant item against the current source and recorded evidence.
2. Select the next useful open item. Trace its real application path and consult the linked GODVIEW Knowledge research when applicable.
3. Implement the change, verify the affected behavior and run relevant regression checks. Use disposable fixtures and preserve existing settings and working behavior.
4. Record the exact revision, commands, results, scope and limitations in the [roadmap evidence](docs/roadmap-evidence.json). Follow the [verification guide](docs/ROADMAP-GUIDE.md). Mark an item verified only after its full acceptance criteria are demonstrated in the integrated application.
5. Regenerate the roadmap with `node tools/roadmap.cjs`. Run `node tools/roadmap.cjs --check` and continue with the next item.

## Verification

Build the Windows Release application and run `pwsh -NoProfile -File tests/Offline.ps1` for relevant changes. Add focused tests for the changed path and meaningful failure cases. Distinguish synthetic checks from physical-device acceptance. Record remaining work when evidence is partial.

## Research

Use [GODVIEW Knowledge](https://github.com/Drewlized/GODVIEW-Knowledge) for original sources, alternatives and implementation guidance. Check compatibility against the current application. Keep local processing and user preferences intact. Measure performance and task success on comparable workloads.

Use the [Skydive scorecard](docs/SKYDIVE-SCORECARD.md) for observable targets and the [engineering directive](docs/ENGINEERING-PROMPT.md) for the full workflow. The canonical directive is maintained in GODVIEW Knowledge.

Work on `main` by default. Preserve existing changes and history. Record exact revisions and avoid deploying or changing personal settings during verification.
