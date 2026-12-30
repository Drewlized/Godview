# Conversational intent verification

## Negative commands and audio intent · 2026-12-30

- [85ddb1a362a6581663469c460e9ed0966c4c1de3](https://github.com/Drewlized/Godview/commit/85ddb1a362a6581663469c460e9ed0966c4c1de3) changes Popup.Run and HoldNegatedSpeech. Check original and rewritten requests, including typed negation. Only spoken fragments arm the six-second hold. Popup.Verify covers split targets, clean follow-ups, literal text and both rewrite directions.
- [d9500a3a7ac4486a90e64c483c2394e8a06b4c82](https://github.com/Drewlized/Godview/commit/d9500a3a7ac4486a90e64c483c2394e8a06b4c82) changes Intent.IsDiscussion and SupportsAudio. Split “don t” is discussion. Require exactly one direction among louder, quieter, mute and unmute, including indirect aliases. Popup.Verify exercises four conflicting requests against all four operations and two clear aliases.

A V8 replay of the extracted command pattern matched seven negative and rejected six control phrases. A separate replay of the audio predicates found two directions for each of four conflicts and one for each of two clear aliases. These checks omit address stripping, .NET regex behavior and dispatcher state. They establish no physical or latency result.

To reproduce, run `pwsh -NoProfile -File tests/Offline.ps1` on Windows. Next replay typed and live turns with output instrumentation. Check that “please don't open” followed by “YouTube” causes zero launches, a fresh “open Paint” remains eligible, and conflicting audio requests cause zero mixer writes. Include expiry, cancellation, changed microphone session and early local routes. Keep P0-04 and P0-05 open.

`node tools/roadmap.cjs`, `node tools/roadmap.cjs --check` and `node tools/roadmap.cjs --self-test` passed.

### Windows evidence

[Run 75](https://github.com/Drewlized/Godview/actions/runs/52739974019) passed 147 original offline checks at 85ddb1a. [Run 76](https://github.com/Drewlized/Godview/actions/runs/52740148056) passed 152 at d9500a3, including the additional audio cases. Both runs passed all three jobs, including candidate and baseline startup and restart. The synthetic Paint fallback was skipped. Run 76 also passed 21 preference and 40 update discovery checks. Live device and desktop effects remain unmeasured.
