# Windows regression evidence

## Speech disagreement and directional targeting

### P0-04 · R-002

[8966c40](https://github.com/Drewlized/Godview/commit/8966c4070d1c84090f347937e764fec6b687177b) shares Popup.GuardedAction between HoldNegatedSpeech and ConflictingPolarity. FinalizeWords resets predictions on lost negation. SelectionConflict compares Intent.AudioDirection for two distinct, unambiguous adjustments, including named aliases. An explicit stop still bypasses audio comparison. This is a transcript check after recognition. It cannot recover negation omitted by both recognizers.

Next replay synchronized streaming and final audio with an active action, cancel during refinement, then deliver the old callback after a new session starts. Log zero stale actions, actual mixer writes, missed stops and interruption delay.

### P0-07 · T-173

[61bf56d](https://github.com/Drewlized/Godview/commit/61bf56d4ed7d1febc0de47d1644bd2423afe69ed) changes Desktop.DirectClick and adds DirectionalIndex. Resolve left/right and top/bottom by control center on the specified axis. Equal extreme centers leave the request ambiguous. Ordinal selection keeps reading order. Tests include negative origins, reversed enumeration, unequal widths and empty bounds. This evaluates UI Automation geometry only. It does not establish OCR accuracy, occlusion handling or tolerance to near ties.

Next use a disposable WPF window with two aligned buttons named Settings. Verify no input for a tied rightmost request, move one button, then verify exactly one invocation of the correct target. Repeat across mixed DPI displays, with a layout change before dispatch.

Earlier evidence remains relevant for [prediction invalidation](https://github.com/Drewlized/Godview/blob/fc9cbeb0596e32a1fa053a9ae0424f50eaab7b57/docs/verification/visual-context-and-timing.md) and [guide aliases](https://github.com/Drewlized/Godview/blob/ff33cccbc8946fd2f08f9fc3bb148182ba821b9f/docs/verification/site-and-guide.md). No scorecard change pending matched trials.

### Windows checks

[Run 81](https://github.com/Drewlized/Godview/actions/runs/52741369067) passed 159 offline checks at 8966c40. [Run 82](https://github.com/Drewlized/Godview/actions/runs/52741553790) passed 162 at 61bf56d. Both passed all three jobs including Windows production compilation and candidate and baseline startup/restart. The original offline suite passed without synthetic Paint fallback. Reproduce using `pwsh -NoProfile -File tests/Offline.ps1` on Windows. These runs predate the concurrent inspection changes. Test the combined revision before claiming integrated acceptance.

See also [inspection binding](inspection-and-toggle.md). Roadmap generation, --check and --self-test passed.
