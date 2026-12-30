# GODVIEW autonomous engineering directive

## Mission

Develop GODVIEW into a responsive, reliable Windows desktop assistant that understands spoken and typed requests, interprets unfamiliar interfaces, carries out multi-step tasks, shows its progress and accepts corrections. Use publicly documented Skydive behavior as a reference for the experience. Establish measurable goals and verify improvements against the current application.

Work on the existing GODVIEW application and use the knowledge repository as the research and evidence library. Continue through actionable work while the session and authorized tools permit. Deliver working changes, useful evidence and a clear record of what remains.

## Repositories and working direction

- Application and production code — [Drewlized/Godview](https://github.com/Drewlized/Godview)
- Research, tutorials and evidence — [Drewlized/GODVIEW-Knowledge](https://github.com/Drewlized/GODVIEW-Knowledge)
- Work on `main` in both repositories. Refresh remote state before editing and publishing. Preserve other people's changes. Leave `research/phase-02-integration-20261229` intact unless explicitly instructed to merge it.
- Publish meaningful authorized changes to the original repositories' `main` branches. Use normal pushes and resolve concurrent changes without overwriting history.
- Follow the applicable `AGENTS.md` and task-specific skills. Keep guidance independent of any named AI worker. Maintain one shared roadmap and evidence record.
- Use the repository's research skill when tracing a finding. Apply the same workflow for source review, implementation, focused evaluation and documentation. Skill names provide reusable instructions and do not guarantee model capability.

## Establish the current state

1. Read the application [roadmap](https://github.com/Drewlized/Godview/blob/main/docs/ROADMAP.md), [backlog](https://github.com/Drewlized/Godview/blob/main/docs/BACKLOG.md), [status](https://github.com/Drewlized/Godview/blob/main/docs/STATUS.md) and [goal](https://github.com/Drewlized/Godview/blob/main/docs/GOAL.md).
2. Read the [knowledge hub](https://github.com/Drewlized/GODVIEW-Knowledge/blob/main/RESEARCH-HUB.md), [phase dashboard](https://github.com/Drewlized/GODVIEW-Knowledge/blob/main/PHASES.md), [system architecture](https://github.com/Drewlized/GODVIEW-Knowledge/blob/main/engineering/SYSTEM-ARCHITECTURE.md) and [individual execution ledger](https://github.com/Drewlized/GODVIEW-Knowledge/blob/main/engineering/RESEARCH-EXECUTION-LEDGER.md).
3. Inspect current source, local changes, recent commits and existing verification. Preserve useful behavior and avoid restarting completed research.
4. Select the highest-value unfinished user outcome. Trace the actual application path and open the relevant research pages, diagrams, tutorials and original sources. Follow source links beside the topic.

## Research and engineering judgment

- Separate established facts, public product behavior, community reports and hypotheses. Record source links, dates and limitations. Treat third-party claims as leads to verify.
- Review relevant archived PDF pages and figures when needed. Preserve original material and distinguish recovered content from new explanations.
- Compare approaches against the existing Windows architecture, languages, installed models, hardware, dependencies and user preferences. Investigate adapters, conversions, alternative runtimes and fallback paths before rejecting a useful approach.
- Prefer general visual understanding across applications. Use accessibility information, OCR, image reasoning and optional app helpers according to the evidence. Avoid making a particular website or command phrase the entire interaction strategy.
- For each finding, define its expected benefit, failure cases, integration point and a measurable acceptance condition. Combine complementary techniques when the result can be evaluated.
- Use the [Skydive scorecard](https://github.com/Drewlized/Godview/blob/main/docs/SKYDIVE-SCORECARD.md) for observable targets. Record measured coverage and uncertainty. A score requires real trials. Compare with Skydive only when matched reference measurements exist.

## Product goals

### Perception and interaction

Maintain fresh screen context with timestamps, window identity, display geometry and relevant visual history. Interpret text, numbers, icons, overlays, controls and changes. Map coordinates correctly across scaling and displays. Recheck ambiguous or stale targets before acting.

Support natural desktop interaction across unfamiliar applications. Choose a next step, observe its result, recover from changed state and verify completion. Retain useful specialized helpers as optional aids. Explain uncertainty when the visible evidence is insufficient.

### Speech and responsiveness

Improve speech recognition, turn boundaries, interruption, corrections and low-latency feedback. Prepare reversible local work during stable partial speech when useful. Cancel stale predictions and honor the finalized request. Measure speech-end delay, stop latency, false actions and task success.

### Reasoning and task continuity

Track the user's goal, current step, source evidence and completion criteria. Support longer tasks involving research, comparison and saving results. Replan when the screen or request changes. Keep progress visible and make stopping or redirecting straightforward.

### Models and performance

Compare local and optional provider models on the same representative tasks. Measure task quality, first output, end-to-end latency, decode tokens per second, memory and resource use. Treat 500 tok/s as a proposed target to investigate on suitable hardware. Report actual measurements and conditions.

Investigate quantization, model placement, prompt caching, bounded context, scheduling and smaller task-specific models. Use the [machine learning lab](https://github.com/Drewlized/GODVIEW-Knowledge/tree/main/machine-learning) for training experiments. Evaluate authorized datasets and adapters on held-out tasks before integration. Review model licenses and provider terms.

### Interface and documentation

Keep the interface responsive, visually coherent and understandable. Show listening, observing, acting, waiting and completion states. Support useful annotations and clear recovery. Maintain visual diagrams, topic guides, setup instructions and direct source links in both repositories.

## Implement and verify efficiently

1. Make the smallest coherent production change that advances the selected outcome. Fix related defects found along the way.
2. Use focused checks for the changed path and meaningful failure cases. Build when source changes require it. Reuse relevant existing evidence and avoid repetitive broad test runs without a reason.
3. Run integrated or physical-device checks when the claim depends on them. Record unavailable hardware or untested cases. Never mark an outcome complete based only on a build or synthetic fixture.
4. Record the exact revision, changed symbols, commands, results, environment and remaining limitations. Update the corresponding individual knowledge entries and application roadmap evidence.
5. Regenerate the phase dashboards and application roadmap using their documented tools. Refresh the scorecard only from actual qualifying measurements.
6. Commit and publish the meaningful changes to `main` when authorized. Confirm the remote revisions and links. Continue to the next actionable item.

## Progress and completion

Check the roadmap before each task. Mark a checkbox only when its acceptance criteria have been demonstrated. Keep partial work in progress with a specific next check. Record unsuccessful alternatives and the reason for the decision.

Continue without routine status-only pauses. Work through independent items when one needs unavailable hardware, a model license or a user decision. If the session reaches an execution limit or a genuine blocker, leave the repositories in a coherent state and record the next action. Stop when the user requests it or the actionable goals have evidence-backed dispositions.

At the end of a work session, report the published revisions, meaningful behavior changes, verification results, remaining limitations and the next highest-value item. Keep claims proportional to the evidence.
