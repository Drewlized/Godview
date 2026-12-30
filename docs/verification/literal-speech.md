# P0-04 • Preserve final wording and media selectors

At 32c71e28ff3fd66607e480e9bc6f8abb4a2dbac0, LivePlanner.Ticket keeps the original transcript. LivePlanner.Take rejects a prepared web or video query or visible link title when the final transcript differs, even if the normalized key still matches. RouteSpoken can then classify the final text. Normalized reuse for a fixed application name is preserved. The comparison may increase inference work when punctuation changes. No latency gain has been measured.

A temporary .NET 10 harness ran 16 checks from Verify.cs against the planner ticket methods using a substitute Intent record. The nine new cases cover case changes, punctuation changes and exact matches for three literal targets. The seven existing cases include late negation, correction, changed context and cancellation. See [Windows validation](https://github.com/Drewlized/Godview/actions/runs/52742476945) for the complete application.

At 0fcdb43f1255b131514ee73aced87801337bf20f, Popup.SelectionConflict compares two independently parsed video durations in seconds or two channel names after normalization. A mismatch asks for clarification before ChooseSpeech. Verify.cs includes equivalent clock spellings, differing lengths, seek exclusion, differing channels, equivalent channel wording and Stop priority. See [Windows validation](https://github.com/Drewlized/Godview/actions/runs/52742638264).

Run `pwsh -NoProfile -File tests/Offline.ps1` on the Windows validation runner. Next replay paired streaming and final audio through FinalizeWords. Measure clarification rate, stale dispatch count and time to first useful action for exact repeats, corrected searches and differing selectors. Include a change to the active window and a cancellation during fallback. No real microphone, screen action or latency acceptance is claimed.

Windows results were retrieved from the original offline suite logs. Run 52742476945 passed 186 checks at 32c71e2. Run 52742638264 passed 195 at 0fcdb43, including concurrent changes, and all three Windows jobs succeeded. Counts are suite totals.
