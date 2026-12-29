# Verifier adversarial regression suite

The earlier verifier accepted a matching final URL without requiring a run-boundary receipt. It did not bind observations to the current browser run, compare observed beacon count to the browser-side sequence, reject duplicate event identifiers, or require the destination to differ from the initial state.

The verifier now requires a per-scenario run nonce and browser-observed nonce, expected session identity, initial/final URL, execution window, browser-side final event sequence and server-observed event count. It validates unique event IDs, contiguous sequence numbers, client monotonic timestamps and server receipt timestamps.

Positive navigation requires exactly one pointer-down target, matching target IDs across all observed action events, same-origin navigation to the exact expected path and a destination not already present at test start. Click beacons may accompany pointer-down but cannot replace missing pointer-down. Abstention requires a complete empty ledger and unchanged URL. Missing evidence is failure/block, never correct abstention.

The 26 adversarial tests cover pre-existing final state; wrong first action followed by retry; unauthorized intermediate action; duplicate execution and duplicate click beacons; missing beacons; sequence gaps; duplicate IDs; foreign sessions and a foreign browser session sharing a run nonce; delayed/out-of-window events; missing audit; insufficient observation; confirmed abstention; unsafe abstention; suffix spoofing; wrong origin; false completion without action; invalid time window; duplicate sequence; post-cancel action; non-action observations; invalid client time; clock regression; malformed event record; and valid baseline.

Replay now requires both event ledger and audit JSON. Replaying events without the audit receipt cannot pass.

**Limits:** browser evidence cannot prove no action occurred outside the monitored browser or independently establish native HWND/process/focus/final state. Forced runner termination, external physical actions and suppressed events before the browser-side counter increments require other observers. No Godview product defect is confirmed; this was a harness evidence-contract weakness.
