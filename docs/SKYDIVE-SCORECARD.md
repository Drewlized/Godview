# Skydive comparison scorecard

![Measured coverage and target score range](SKYDIVE-SCORECARD.svg)

This is a GODVIEW readiness measure against proposed observable targets. It does not establish parity with Skydive.

| Measure | Current result |
|---|---|
| GODVIEW target score | Not fully measured |
| Measured coverage | 0% of target weight |
| Possible score range | 0.0–100.0 / 100 |
| Matched Skydive comparison | Not measured |

## Observable targets

| Area | Weight | Target or pass condition | GODVIEW result |
|---|---:|---|---|
| Task completion | 20 | Finish the requested multi-step task and verify the result. | Unmeasured |
| Visual grounding | 15 | Identify the intended visible target on an unfamiliar interface or correctly abstain. | Unmeasured |
| Visual response | 15 | Respond to a new visible cue with the correct action; time cue to verified action. Proposed p95 ≤ 1000 ms. | Unmeasured |
| Spoken intent | 10 | Interpret the spoken request and its corrections correctly. | Unmeasured |
| Interruption | 15 | Stop or redirect pending work correctly; time stop cue to quiescence. Proposed p95 ≤ 500 ms. | Unmeasured |
| Early preparation | 10 | Prepare during speech when appropriate and follow the finalized intent. | Unmeasured |
| Visual feedback | 5 | Show the requested annotation at the correct location without obstructing input. | Unmeasured |
| Recovery | 10 | Recover from a changed window or failed step and verify the final result. | Unmeasured |

## Interpret and update

A dimension needs at least 20 integrated trials. Its score is the pass fraction multiplied by the weight, with timed dimensions additionally multiplied by min(1, target / p95). Count failures in the pass fraction. Compute p95 on successful timed trials and report failures separately. Missing dimensions contribute uncertainty to the range. A complete score requires all dimensions.

See the [measurement protocol](skydive-scorecard/README.md) and [recorded runs](skydive-scorecard/runs.json).
