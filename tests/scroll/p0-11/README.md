# P0-11 scrolling regression fixture

This disposable page contains no personal data and makes no external requests. Run a local HTTP server from this directory (for example `python -m http.server 8765 --bind 127.0.0.1`) and open `http://127.0.0.1:8765/fixture.html` in an isolated Chrome/Edge profile on a Windows development desktop. Do not use file:// for the browser path: Godview's WebPage helper recognizes HTTP(S) documents.

The status panel records document ID and pixel offsets. "Arm after next scroll" schedules the chosen mutation after the first scroll event; "Start timer now" schedules immediately. Reset between runs. Browser events are NOT dispatch counts. Use a debugger or bounded local instrumentation to count native/UIA dispatches and to inject a deterministic change between target acquisition and final dispatch (the existing `before` or `checkInput(false)` callback).

Run baseline and patched builds on the same isolated Windows machine, browser, viewport, monitor layout and input method. At least three phrasings (e.g. "scroll down", "could we scroll down a little?", "keep scrolling"), a second layout and negative case are required. Record the actual parsed direction/size, start and end offsets, target, number of dispatches, exact reply, outcome and latency. Distinguish typed from real microphone input. Do not assume every phrasing is currently accepted.

| Scenario | Procedure | Required outcome |
| --- | --- | --- |
| Document | Page layout; down, up, down a little | Correct direction, verified nonzero movement, no pointer takeover or retries |
| Smoothness | Repeat regular and smooth/short requests 20 times each, starting away from edges | Report actual distance and median/p95 elapsed time, compare baseline; no false success |
| Pane | One pane layout; scroll down and repeat | Same pane only; unchanged document and other offsets |
| Two panes | Split layout; centre in gutter, then explicitly point at a pane | Ambiguous unpointed request abstains; pointed move affects only chosen pane |
| Pre-dispatch race | Stop just before final guard, replace pane or reveal modal in same renderer, resume | No dispatch to wrong pane; explicit rejection |
| Navigation race | Arm Navigate with 0/150/500 ms; scroll | If mutation precedes verification, no success and no extra dispatch; new document unchanged by retry |
| Replacement race | One pane; arm Replace; scroll | If mutation precedes verification, no success for stale owner; replacement offset remains zero |
| Modal race | One pane; arm Cover; scroll | No false success for stale/covered pane or retry on modal |
| Dynamic range | Start timer Append without scrolling, then scroll with Append armed | No success inferred from changed range alone; safe uncertainty acceptable; no retry |
| Repeat expiry | Verified scroll, then repeat promptly; reset/reload, change range or wait >20 s before repeat | Valid repeat stays in pane; stale repeat rejected |
| Boundary | Up at top, down at bottom | Explicit edge reply, no retry |
| Takeover and stop | Focus another disposable window or cancel before dispatch and during settlement | No dispatch after cancellation; no verified success after detected takeover |
| Native / displays | Repeat on isolated native WinForms/WPF list, portrait and mixed-DPI layouts | Verify intended pane and native UIA operation; no unrelated movement |

For timed races, repeat at a controlled breakpoint so the mutation precedes verification; a result completed before a mutation is not a failure. Do not pause the UI thread of the browser itself. Run both `NavigateScroll` and the pointed `IndependentScroll` route. Verify that after a failure, a follow-up repeat cannot use the failed context. Check no new input is sent automatically on uncertainty.

Optional fixture-only smoke script: `python fixture_smoke.py` with Python, Playwright and Chromium installed. This validates the HTML fixture using DOM scroll operations, not Godview or Windows UIA. It is separate from `tests/Offline.ps1` to avoid touching another worker's test runner. See the accompanying handoff report for results and limitations.
