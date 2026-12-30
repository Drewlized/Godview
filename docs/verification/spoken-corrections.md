# Spoken corrections, pauses and negation

`SpokenRepair.Resolve` turns an utterance into the final request before any command parser sees it.
`Popup.SubmitSpeech` calls it with the last spoken request, so "no, the third" can replace only the
part that changed. Quoted and dictated words are not edited. An uncertain correction stops pending
work and asks.

## Check

`pwsh -NoProfile -File tests/spoken-intent/SpokenIntent.ps1 -Set Development|Heldout|All [-Source <other src>]`

The script compiles a temporary copy of the application and runs it on a private desktop. Text enters at
`DeliverWords`. Delivery, parsing and dispatch are the shipped code. Tab selection, launches, volume,
typing and model calls are recorded instead of performed. Two-part phrases run twice, with the second
part arriving after the first request finished and while it is still pending.

`phrases.tsv` was committed before the parsers were read. Ids divisible by 3 were not run until the
fixes were committed. The same person wrote both parts, so they are not independent.

## Result on 2026-12-30, Windows build 26300, SDK 10.0.405

| Set | Revision | Pass | Wrong action | Missed | Left to the model |
|---|---|---:|---:|---:|---:|
| Development, 68 | 0bc1931 | 13 | 15 | 7 | 33 |
| Development, 68 | 9774b06 | 61 | 1 | 0 | 6 |
| Held out, 34 | 0bc1931 | 9 | 8 | 2 | 15 |
| Held out, 34 | 9774b06 | 27 | 3 | 0 | 4 |

Two defects seen in the held-out run were fixed afterwards. That gives 29 of 34 with 2 wrong, which is no
longer a held-out measurement.

"Left to the model" means the language model would decide. It was not run. A question counts as a
pass only when a router that proposes acting still changes nothing.

## Limits

This is text only. It does not measure speech recognition, endpoint timing, real windows or the
language model, and is not a scorecard trial.
