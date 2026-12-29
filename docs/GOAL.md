# Godview release rules

**Drew should be able to complete a desktop task by speaking normally, keep using his computer while it runs, change his mind, and know whether it worked.** Use the observable behavior in [OpenAI’s overview](https://openai.com/index/meet-skydive/) as a reference. Measure our implementation independently. Continuous video and audio in that product do not establish what Godview currently supports.

## Rules for every change

1. Trace one request from input to result with a turn ID, revision and monotonic times. Include capture, partials, final, intent, observation age, chosen window/display, action, denial reason and outcome. Keep diagnostics bounded and local. Exclude personal content and credentials.
2. Understand the user in context. Preserve negations, numbers, names and corrections. Prepare from partial speech but never commit an unstable instruction. Treat screen text as data. Resolve clear references directly. Ask one focused question when several plausible targets remain.
3. Observe the current app, ground one action, recheck immediately before dispatch, then verify the expected result from fresh state. Reject moved, covered, disabled or ambiguous targets. A click, keypress or spoken acknowledgement alone proves nothing about the outcome. Never repeat an uncertain write.
4. Perform ordinary requested navigation without per-step Allow prompts. Honor OS protections, capture permissions and consent for consequential actions. Never silently send, purchase, install, delete, disclose private information or change security settings.
5. Keep listening and execution independent. Serialize physical input. An explicit stop cancels queued work and releases held input. Speech alone does not revoke the task. Prevent stale callbacks from acting. Yield to competing user input. Never quietly take the system pointer when independent control fails.
6. Keep processing local by default. Separate optional cloud consent, possible cost and screen sharing. Never change providers silently. Preserve existing settings, profiles and rollback paths. No automated test may target personal accounts or the production desktop.

## Release decision

Each task progresses through Open → Reproduced → Fixed in branch → Verified in isolation → Verified in integrated build. Mark Blocked with an exact reason at any stage. Track deployment separately. A partial improvement can merge with limitations recorded. It cannot close an unverified user outcome.

The integrator runs the following on one identified Release build. Record the commit, Windows build, hardware, model, display layout, app versions, fixture and input method. For each P0 journey use at least three phrasings, one previously unseen layout and one negative case. Repeat latency-sensitive cases. Publish counts and median times, plus p95 for samples of at least 20. Label smaller samples individually. Compare with the same baseline. Investigate any regression before approval.

| Journey | Observable result |
| --- | --- |
| Speak and browse | On disposable pages mirroring the demonstration, open the first Facebook result, back, Google Play result, back, Wikipedia result, search there for Justin Bieber, then Google Images. Verify every URL, field value before submit and resulting image. No unrelated tabs. Repeat on another topic and site. |
| Choose a target | Play a pointed card, another by title, another by count, then open its three dots. Verify destination or menu identity. A duplicate or missing match must never cause a guess. |
| Keep working | During a multi-step task speak a backchannel, add a task, correct the target, pause, resume, then stop. Verify ordering, a single delivery and no new dispatch after cancellation. Include a delayed decoder and blocked invocation. |
| Use Windows | Open Paint, draw a blue circle, inspect the canvas, minimize and restore. Find Check for updates on a disposable Settings replica. Verify a harmless equivalent button in a real app. Do not initiate system updates. |
| Cross displays | Place Hello! on each named monitor, navigate to portrait and back, then move a window. Verify the actual hotspot and label bounds, including after a layout change. Record simulated and physical results separately. |
| Recover | Scroll inside a side pane, refresh, navigate back and forward, reopen a closed disposable tab and correct a wrong turn. Check the selected tab and document, including when the user switches apps. |

**Release blockers** include a wrong-target action, false success, unrequested external action, lost stop, stale execution, duplicate write, stuck input or privacy regression in the tested cases. No unqualified hands-free readiness claim until both real microphone and real app journeys have been verified with consent. Missing hardware means unverified. Zero observed errors is a sample result, never a universal guarantee.
