# Measure progress toward Skydive-like interaction

Open the [scorecard](../SKYDIVE-SCORECARD.md). It measures GODVIEW against proposed observable targets. The targets and weights are engineering choices. They are not OpenAI's internal benchmarks or evidence of parity.

## Run a comparison

1. Use disposable Windows test data and a fixed task set. Record the application revision, model and runtime versions, hardware, display scale, settings, workload and date. Use the same environment description and comparison ID for matched runs.
2. Exercise each area at least 20 times. Vary the starting state and include unfamiliar apps, corrections and failures. Keep per-trial outcome and timing records. Use consented input and avoid personal data.
3. Define success before running. Time visual response from the first visible cue to the first verified useful action. Time interruption from the stop cue until pending work is quiet. Compute p95 from successful trials using nearest rank, and count all failed trials in the pass fraction. If none succeed, leave p95 null.
4. Record results in `runs.json`, link a local evidence file containing the trial counts and method, and select the candidate run by ID. Add a reference run only when Skydive has actually been measured under matched conditions. Record platform differences when exact matching is impossible and leave the comparison unselected.
5. Run `node tools/skydive-scorecard.cjs` to regenerate the scorecard. Run `node tools/skydive-scorecard.cjs --check` and `node tools/skydive-scorecard.cjs --self-test` to check the output.
6. Update the knowledge snapshot with `node tools/skydive-scorecard.cjs --export-knowledge <knowledge-repo>/engineering/SKYDIVE-SCORECARD.md` when publishing a new result.

## Trial definitions

| ID | Example workload |
|---|---|
| tasks | Open an unfamiliar app, enter a requested value and verify the saved result in a disposable document. |
| visual | Locate a specified label or icon among duplicates, overlays and moved windows. Verify the target or abstain when ambiguous. |
| response | Reveal a new menu item or change a value. Measure the time until a correct useful action is verified. |
| speech | Speak requests with pauses, corrections and negation. Compare the final action with the intended request. |
| interrupt | Stop or redirect while a multi-step task is pending. Confirm that old work ceases and the new intent is respected. |
| overlap | Give a request in stages. Observe useful preparation during speech and correct handling of the final request. |
| overlay | Ask for an annotation on a specified control. Check placement, removal and normal pointer interaction. |
| recovery | Change the window or cause a recoverable step failure. Confirm re-observation and verified completion. |

## Run record

Each run needs `id`, `product` (`godview` or `skydive`), `revision` (full 40-character Git SHA for GODVIEW or app version for Skydive), `scope` set to `integrated`, `environment`, `comparison_id`, `date`, `evidence` and `metrics`. Each metric has `id`, `trials`, `passed` and, for response and interruption, `p95_ms` when any trial passed. Select runs with the top-level `candidate` and `reference` IDs. Keep earlier runs in the array.

For example, a *format illustration only* is `{"id":"visual","trials":20,"passed":17}`. Do not enter illustrative values as measurements. The tool validates structure and arithmetic; a reviewer must inspect the evidence and confirm that the trials were real and comparable.

For reproducible counts, store reviewed outcomes in a local JSONL evidence file. Each line has an area `id`, a unique positive `trial` number and a Boolean `passed`. Successful response and interruption trials also need `elapsed_ms`. Run `node tools/summarize-skydive-trials.cjs <trials.jsonl>` to produce the metrics array. The tool computes nearest-rank p95 over successful timed trials. Keep the method and environment in the accompanying evidence record.

## Scope

Offline fixtures, model token speed and isolated unit tests are useful diagnostics. Integrated task scores require observed outcomes. The public [Skydive overview](https://openai.com/index/meet-skydive/) and [help guide](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows) describe behavior. They do not supply a directly comparable Windows benchmark for this protocol.
