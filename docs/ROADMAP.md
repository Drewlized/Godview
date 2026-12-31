# Godview roadmap

[Acceptance criteria](BACKLOG.md) · [Existing results](STATUS.md) · [Evidence records](roadmap-evidence.json)

Check this page before work. Update the evidence record after verification and regenerate with `node tools/roadmap.cjs`. A checked item requires evidence of the full integrated acceptance criteria. Partial and fixture results stay open or in progress.

## P0

- [ ] **P0-01 · Trace silent failures** — In progress · [Evidence](../docs/verification/inspection-and-toggle.md) · [Latest record](../docs/verification/recovered-voice-fixes.md)
- [ ] **P0-02 · Microphone and English recognition** — In progress · [Evidence](../docs/verification/microphone-packet-gaps.md) · [Latest record](../docs/verification/interruptions-and-pointed-questions.md#matched-audio)
- [ ] **P0-03 · Noise, echo and speaker filtering** — In progress · [Evidence](../docs/verification/echo-correlation.md) · [Latest record](../docs/verification/interruptions-and-pointed-questions.md#revised-stop-commands)
- [ ] **P0-04 · Turn boundaries and concurrent tasks** — In progress · [Evidence](../docs/verification/movement-and-cancellation.md) · [Latest record](../docs/verification/interruptions-and-pointed-questions.md#speech-output-interrupted-during-a-read)
- [ ] **P0-05 · Conversational intent** — In progress · [Evidence](../docs/verification/negative-commands.md) · [Latest record](../docs/verification/spoken-corrections.md)
- [ ] **P0-06 · Screen freshness and coverage** — In progress · [Evidence](../docs/verification/movement-and-cancellation.md) · [Latest record](../docs/verification/stream-and-input-replay.md#foreground-switches-during-capture)
- [ ] **P0-07 · Accurate targeting** — In progress · [Evidence](../docs/verification/movement-and-cancellation.md) · [Latest record](../docs/verification/stream-and-input-replay.md#queued-control-identity)
- [ ] **P0-08 · Video and content cards** — In progress · [Evidence](../docs/verification/card-retry.md) · [Latest record](../docs/verification/recovered-voice-fixes.md)
- [ ] **P0-09 · Browser scope** — In progress · [Evidence](../docs/verification/display-search-routing.md)
- [ ] **P0-10 · Browser history and tabs** — In progress · [Evidence](../docs/verification/tab-identity.md) · [Latest record](../docs/verification/vertical-tabs.md)
- [ ] **P0-11 · Smooth scrolling** — In progress · [Evidence](../docs/verification/scroll-settlement.md)
- [ ] **P0-12 · Launching and window placement** — In progress · [Evidence](../docs/verification/window-placement.md) · [Latest record](../docs/verification/type-freely-and-start-early.md)
- [ ] **P0-13 · Independent pointer** — In progress · [Evidence](../docs/verification/endpoint-and-pointer.md)
- [ ] **P0-14 · Takeover and recovery** — In progress · [Evidence](../docs/verification/input-takeover.md)
- [ ] **P0-15 · Windows actions** — In progress · [Evidence](../docs/verification/controls-and-retries.md#keyboard-focus-at-dispatch)
- [ ] **P0-16 · Load and response time** — In progress · [Evidence](../docs/verification/visual-context-and-timing.md) · [Latest record](../docs/verification/interruptions-and-pointed-questions.md#startup-and-shutdown-observations)
- [ ] **P0-17 · Permissions and task continuation** — In progress · [Evidence](../docs/verification/risky-labels.md) · [Latest record](../docs/verification/interruptions-and-pointed-questions.md#cancel-pending-provider-work)
- [ ] **P0-18 · Voice and appearance settings** — In progress · [Evidence](../docs/verification/windows-motion.md) · [Latest record](../docs/verification/controls-and-retries.md#windows-settings-and-startup)
- [ ] **P0-20 · General visual understanding** — In progress · [Evidence](../docs/verification/visual-context-and-timing.md) · [Latest record](../docs/verification/interruptions-and-pointed-questions.md#pointed-questions)

## P1

- [ ] **P1-01 · Multilingual speech** — In progress · [Evidence](../docs/verification/multilingual-app-requests.md)
- [ ] **P1-02 · Annotations and live feedback** — In progress · [Evidence](../docs/verification/inspection-and-toggle.md)
- [ ] **P1-03 · Display geometry** — In progress · [Evidence](../docs/verification/display-sheet-coordinates.md)
- [ ] **P1-04 · Camera control** — In progress · [Evidence](../docs/verification/gesture-display-identity.md)
- [ ] **P1-05 · Grounded planning and adaptation** — Open
- [ ] **P1-06 · Voice and appearance settings** — In progress · [Evidence](../docs/verification/audio-endpoint-refresh.md)
- [ ] **P1-07 · Knowledge and visual questions** — In progress · [Evidence](../docs/verification/interruptions-and-pointed-questions.md#provider-changes)

## P2

- [ ] **P2-01 · Model options** — In progress · [Evidence](../docs/verification/cut-off-replies.md) · [Latest record](../docs/verification/local-model-setup.md)
- [ ] **P2-02 · Broader workflows** — Open
- [ ] **P2-03 · Local model adaptation** — Open
