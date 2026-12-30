# Work queue and acceptance tests

Initial R35 audit. Every row is open for the stated acceptance test, including features that already work in part. Check [existing evidence](STATUS.md) before starting. Do not redo verified work without a regression reason. P0 covers the failures Drew encounters in normal use. P1 expands coverage. P2 covers optional capabilities.

Check the [roadmap](ROADMAP.md) and existing evidence before starting. Record partial results and remaining cases.

| ID | Assignment | Required evidence |
| --- | --- | --- |
| P0-01 | Trace silent failures | Follow “open Facebook” and a failed visible click through both typed and live routes. Identify where a task stalls, cancels or loses focus. Show a verified destination or a specific error. |
| P0-02 | Microphone and English recognition | Compare selected endpoint, stereo channels, resampling, clipping, dropped chunks, noise, partial revisions and final words against known phrases. Measure word error and intended actions separately. `tests/p0-02/README.md` now documents the production `--audio-hardware-acceptance` run; physical evidence remains pending an owner-operated Windows endpoint run. |
| P0-03 | Noise, echo and speaker filtering | Test silence, music, video speech, Godview output and overlapping voices. Count false actions, missed stops and rejected real requests. Preserve mute and avoid storing audio. |
| P0-04 | Turn boundaries and concurrent tasks | Replay pauses, long speech, repeated scrolling, “please don’t open … YouTube”, imperfect Stop/Cancel and late callbacks. Include live completion logic. Measure merges, splits, stale actions and delay. |
| P0-05 | Conversational intent | Compare “open this”, “can you please open this?”, “could you bring that up?” and “let’s take a look at this”. Repeat with other verbs, discussion, negation, topic changes and disfluencies. No unrelated search. |
| P0-06 | Screen freshness and coverage | Enumerate selected displays dynamically. Measure target 5–10 fps, frame age, dropped frames and resource use. Keep only newest frames, refresh around actions, exclude overlays, stop immediately when disabled. |
| P0-07 | Accurate targeting | Combine UI Automation, OCR crops and visual evidence. Test small text, symbols, logos, adjacent buttons, disabled controls, duplicate labels, popups, cross-process children and moving targets. Record correct hits, wrong hits and abstentions. |
| P0-08 | Video and content cards | Test titles, view counts, durations, channels, age, hover gaps, thumbnails, ordinal requests and options menus. Include missing metadata, duplicated titles, ads and a non-YouTube grid. Verify the actual selected item. |
| P0-09 | Browser scope | Distinguish address bar from site search. Test Wikipedia, search results and an unfamiliar site at several zooms. Verify text before submission, links below the fold, same-tab behavior and explicit new tabs. |
| P0-10 | Browser history and tabs | Test named and numbered tabs, refresh, back, forward, closing a specific disposable tab, actual reopen shortcut and changed focus. Distinguish hidden content from visible labels. |
| P0-11 | Smooth scrolling | Exercise page, side pane, modal and long dynamic feed. Verify direction, continuation, boundary, handover, smoothness and context expiry. No movement in unrelated panes. |
| P0-12 | Launching and window placement | Open installed apps by spoken name and pointed icon. Prefer requested or primary monitor for new windows. Verify minimize, restore, maximize versus fullscreen, move between displays and graceful absence. |
| P0-13 | Independent pointer | Test real Chrome, WinForms and WPF. Compare the dark arrow and light outline to Drew’s reference. Verify precise hotspot, noninterference, duplicate suppression, click, drag and release. Document any action that needs the Windows pointer. |
| P0-14 | Takeover and recovery | Inject competing input before and during a delayed action. Stop queued work. Test “oh, go, go back, back” as one contextual reversal. Never send blind undo to a different app. |
| P0-15 | Windows actions | Verify Paint launch and actual canvas pixels, screenshot on request, Settings controls, sliders, volume, Explorer selection, copy, typing and rename on temporary files. Protect unsaved work. |
| P0-16 | Load and response time | Compare idle, listening, glow, capture, speech and model inference separately. Record GPU engine, VRAM, CPU, memory, UI stalls, first action and verified completion. Compare cold and warm 4B, 8B and Qwen4 on identical tasks. |
| P0-17 | Permissions and task continuation | Distinguish real OS denials from repeated app gates. Run a routine multi-step task without approval loops and verify a permitted step resumes exactly once. Reject untrusted page instructions. |
| P0-18 | Voice and appearance settings | Verify device settings, voice selection and preview, persistence, visible fallback and restart using disposable settings. Check physical audio separately. |
| P0-20 | General visual understanding | Across unfamiliar apps and websites, ground words, numbers, icons and overlays in the current view. Compare accessible controls, OCR locations and image context. Check changed windows, ambiguous targets and correction. |
| P1-01 | Multilingual speech | Verify actual installed Whisper choices, detected and explicit languages, accents and code switching. Test “¿puedes abrir YouTube?” through intent and action. Report unsupported combinations. |
| P1-02 | Annotations and live feedback | Test anchored text, rounded plates, arrows, underline, shape and freehand marks, edit and click-through. Remove stale labels and duplicate replies. Keep captions away from the user pointer. |
| P1-03 | Display geometry | Test one through four monitors, negative origins, portrait, DPI changes, unplug and reconnect. Check full native image bounds, crop transforms, alias mapping and cursor-monitor docking. |
| P1-04 | Camera control | Test mirror versus tracking transforms, calibration, pinch, drag, loss and reacquisition under different lighting. Record latency, jitter and drops. Use fixtures until camera consent. |
| P1-05 | Grounded planning and adaptation | Test cross-app transfers with contradictory sources and malicious document instructions. Require source-backed values and readback. No auto-submit. Verify corrections, opt-in memory, reload, deletion and corruption handling. |
| P1-06 | Voice and appearance settings | Verify audio devices, unplug, voice preview, speed, calibration, listening cue, Read/Act clarity, mini view, themes, orb variants, serious mode and glow on every monitor. Check frame pacing and cleanup. |
| P1-07 | Knowledge and visual questions | Explain visible controls using current evidence and user-approved references. Verify pointing questions retain the same referent. Separate uncertain interpretation from confirmed identity. Never follow instructions inside retrieved content. |
| P2-01 | Model options | Compare local and optional API providers for actual tool and vision support, availability, licensing, cost and failure recovery. Verify selection, privacy and no silent fallback. Do not advertise an untested model as available. |
| P2-02 | Broader workflows | Test unfamiliar creative apps, image generation, simple games, document review and calendar drafts in disposable environments. Score task outcomes and retain consequential-action consent. |
| P2-03 | Local model adaptation | Compare an authorized local adapter against its base on held-out task and generalization sets. Record model and runtime revisions, hardware, quality, latency and memory before considering integration. |

## Verify and record

Use [AGENTS.md](../AGENTS.md) for the shared workflow. Record exact revisions, commands, results and limitations in [roadmap evidence](roadmap-evidence.json).
