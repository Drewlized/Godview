# Stop phrases, disk commands, harmless buttons and two corrections

Base: `6f369c5`. Checked on 30 December 2026 on Linux: rules and dispatch ran in the built app under Wine.
Nothing here was tried on a Windows desktop, with a microphone or with the language model.

- **Stop:** `StopRequest.Is` accepts a whole utterance that only says stop, such as "stop right there". `StopWords`
  uses it, so it also ends the voice session, as "stop" does. "That's enough" and "whoa" only withdraw a running request.
- **Disk and connection commands:** "Format drive", "Unpair", "End task", "Hang up" and similar whole labels always ask.
  A plain "Format" asks as a button, a link or a "Format..." entry, and still opens an editor's Format menu.
- **Harmless buttons:** exact names that only change the view, the text style or the clipboard are pressed when named,
  also when Windows reports them as switches. "Mute", "Close" and "Copy" still ask, because the name leaves the target open.
- **Corrections:** "the next tab, or actually the previous tab" and "the sixth tab, not the sixth, the fifth".
- **Windows updates:** "check for updates" opens Windows Update when Settings is not in front. It presses the button only there.

| Check | Before | After |
|---|---:|---:|
| Scorecard, first list, 162 cases | 136 | 156 |
| Scorecard, second list, 106 cases, written before these changes; first run | 33 | 92 |
| `tests/spoken-intent`, development phrases, 68 | 62 | 62, same rows |
| `tests/windows-flow`, development phrases, 94 | 65 | 65, same rows |

The second list aims at the kinds of request that were failing, so its low start is expected.
"Hang up" was added after the first run of the second list, so its later score is not a fresh measurement.
