# GODVIEW work queue

**First priority · VO-92 · Real speech** Run a short spoken WAV through the published executable and its production recognizer. Require a final transcript, then verify the microphone stays in Listening beyond the first decode.

**IN-22 · Windows focus** Keep this marked failing on Windows until the current hosted run confirms the background window came forward and only the intended control received the click. [First passing run](https://github.com/Drewlized/Godview/actions/runs/53194101663).

Use one row at a time. The lead assigns the next open ID in each lane. Read its note, the named code and the relevant test. Skip past conversations. Return the ID, change, check and remaining risk before picking up the next row. Only the lead integrates and pushes.

The **Check** column names a test group on the [local dashboard](../tools/live/README.md). A passing group covers the stated check on that revision. It does not certify the entire [roadmap](ROADMAP.md). **Reviewed** means a completed review or historical comparison. **Follow-up** and **Hardware** are separate acceptance work. A hardware row requires a suitable physical setup. See [measurements and limits](verification/quick-bar.md) and [acceptance criteria](BACKLOG.md).

## Current changes

| ID | Lane | Check | Task | Short note |
| --- | --- | --- | --- | --- |
| VO-92 | Lead | speech-smoke | Decode a real spoken WAV | Select one complete speech folder. Test both joiners, incomplete folders and a conflicting fallback file. Run the published app on a WAV before release. |
| IN-22 | Lead | windows-hosted | Recover the intended target | Require the hosted foreground and control checks. Record wrong-window input, no effects and needless questions separately. |
| IN-24 | Lead | focus-tabs | Remember recent tabs | Preserve names containing dashes. Ignore notification counters. Browser Back moves through pages, while the other tab switches tabs. |
| IN-25 | Lead | focus-command | Return unrecognized phrases | Give locations, languages and settings back to normal routing. A named app cannot fall through to a different window. |
| IN-26 | Lead | focus-launch | Open an installed app | Use a unique installed entry only on a direct switch request. |
| IN-27 | Lead | online-turn | One picture per request | Check the saved preference before a fresh capture. Never send a background preview. |
| UI-31 | Interface | online-window | Keep sensitive screens local | Inspect visible fields, verify the window and check the actual pixels before sharing. |
| VO-16 | Voice | credential-text | Restore streaming words | Release complete words and keep possible secrets back. Preserve everyday numbers and dates. |
| VO-17 | Voice | personal-intent | Match direct actions | Bind the user's verb to the requested control before the single approval question. |
| QA-26 | Checks | focused-credential | Verify field context | Detect code entry from focused control metadata without reading its value. |
| QA-27 | Checks | Hardware | Verify foreground targets | Record right, wrong, no effect and needless questions on disposable Windows applications and browsers. |
| IN-21 | Lead | stream | Cut off repeated sentences | In Brain.cs compare adjacent sentences across event boundaries. Keep one copy, suppress repeated speech and preserve provider failures. Replay 40 copies and time 800 unique events. |
| IN-23 | Lead | Reviewed | Use private windows on request | Test the local mail, account, password and private chat paths with a disposable window. A label cannot become a command. |
| VO-14 | Voice | voice-trust | Accept one spoken yes | Bind both recognition results to one pending review. Reject a second yes, a late one or speech from media. |
| VO-15 | Voice | Reviewed | Keep reading passive | A proposed click or Enter during a read-only task must stop before a confirmation can open. Exercise mail and website instructions. |
| QA-08 | Checks | provider-wait | Filter provider payloads | Refuse credential-bearing requests and unverified screen images before serialization and transmission. Keep installed settings unchanged. |
| UI-18 | Interface | Reviewed | Check late screen replies | In tests/screen-current verify early and ordinary replies against changed titles and targets before showing or remembering them. |
| IN-01 | Lead | Reviewed | Account for the reference | Inventory the supplied folder by relative path and hash. Check all ten XAML templates and the three demo clips. Keep third-party assets out of the app. |
| IN-02 | Lead | Reviewed | Apply the research | Match the Knowledge ledger T-059, T-087, T-128 and T-153 to dispatch, interruption, pointing and queue behavior. Review the actual code before editing. |
| IN-03 | Lead | offline | Offer a Quick layout | In QuickBar.cs default new profiles to Quick. Preserve saved mini styles and check the old layouts in Verify.cs. |
| IN-04 | Lead | offline | Edit in place | In SmallCard.cs collapse duplicate headers for idle Quick drafts. Restore status and controls when a request or review arrives. |
| IN-05 | Lead | offline | Return after sending | Handle Ctrl + Enter through the shared composer. Check focus and request identity before reopening. Test a held key and an empty draft. |
| IN-06 | Lead | steering | Keep typing separate | Exercise SubmitDraft during voice and review in tests/steering. Confirm typing never answers a pending approval. |
| IN-07 | Lead | task-notes | Pin task notes | In the task notes view keep selection across refreshes and clear details on failure. Check pinned, disabled and empty states with synthetic records. |
| IN-08 | Lead | task-history | Protect history | Preserve the default opt-out. Run task-history against sample secrets, retention limits and recorded outcomes. |
| IN-09 | Lead | spoken-repair | Speed up grammar lookup | Reuse only constant patterns in SpokenRepair.cs. Check quoted targets, repeated prefixes and equivalent tab ordinals. |
| IN-10 | Lead | plain-speech | Preserve reported words | Exercise discussion and literal dictation in tests/plain-speech. A quoted command in a report must not turn into an action. |
| IN-11 | Lead | stop-phrases | Respect interruption | Check stop phrases independently of quoted payloads. Test cancellation while a response is pending. |
| IN-12 | Lead | stream | Limit reply work | In Brain.cs bound events and avoid rescanning the whole reply. Replay 800 events, incomplete streams and cancellation while blocked. |
| IN-13 | Lead | provider-wait | Cancel stalled providers | In Providers.cs share the timeout across headers and body. Check late, blocked and oversized responses with the mock handler. |
| IN-14 | Lead | live-capture | Replace stale captures | Keep only the latest pending capture. Check a blocked native read retains its slot until it returns. |
| IN-15 | Lead | early-answer | Expire early labels | Require a matching capture and distinct read ID. Verify old labels cannot supply an answer after the freshness limit. |
| IN-16 | Lead | queued-bounds | Reject pointer drift | In QueuedControl.cs check both points inside the original bounds. Test one-pixel crossings, screen edges and negative desktop coordinates. |
| IN-17 | Lead | move-there | Check movement intent | Link the real queued-control check into move-there. Replay stationary and moved pointer requests with the same window identity. |
| IN-18 | Lead | windows-intent | Preserve Windows requests | Run windows-intent on local command forms. Check that changes to speech handling keep Windows intent routing intact. |
| IN-19 | Lead | speech-completion | Retire stale follow-ups | In SpeechCompletion.cs publish context after admission and forget expired or withdrawn turns. Check bare corrections cannot recover them. |
| IN-20 | Lead | spoken-repair | Recover clear changes | In SpokenRepair.cs allow a named replacement for a refused gesture. Reject ambiguous targets, extra actions and repeated destinations. |
| UI-01 | Interface | offline | Clear dismissed titles | Reset CardTitle.ToolTip in SmallCard.SyncCard on return to the editor. Check the previous notice disappears. |
| UI-02 | Interface | offline | Test stale tooltips | Seed a previous notice in Verify.cs. Assert the restored editor has no title tooltip from the notice. |
| UI-03 | Interface | Reviewed | Check label transitions | Inspect the notes and editor transitions in SmallCard.cs. Look for lingering labels or buttons and run the Release build. |
| UI-04 | Interface | Reviewed | Explain the score | In tools/live/index.html label the ratio as test groups passed and explain pending. Check wrapping on narrow windows. |
| UI-05 | Interface | Reviewed | Show the difference | Calculate the time ratio and milliseconds saved in the benchmark panel. Keep memory in bytes and test all three tabs. |
| UI-06 | Interface | Reviewed | Label matched results | Identify the original matched speech set in What changed. Keep its old count independent from new assertions. |
| UI-07 | Interface | small-bar | Verify bar controls | Inspect tests/small-bar against Popup.xaml. Check the settings shortcut and command menu. |
| UI-08 | Interface | settings-panel | Check settings | Run tests/settings-panel on disposable inputs. Check panel behavior without touching personal preferences. |
| UI-09 | Interface | small-bar | Test menu access | Resolve both WPF naming forms. Assert Paste, task notes, settings and the Esc hint exist in the intended controls. |
| UI-10 | Interface | small-bar | Count the bar tests | Register small-bar in tools/live/verify.ps1. Accept its completed summary rather than partial output. |
| UI-11 | Interface | settings-panel | Show settings checks | Add both UI groups to the dashboard with scope notes. Align README.md with the optional Windows run. |
| UI-12 | Interface | Reviewed | Check UI scripts | Check script parsing in the dashboard and PowerShell runner. Match the group IDs to their summaries. |
| VO-01 | Voice | Reviewed | Locate refusals | Reproduce the ten rejected corrections in tests/voice-trust with idle, active and ending tasks. Keep original expectations. |
| VO-02 | Voice | spoken-repair | Test explicit corrections | Add minimal gesture, draft, recipient, scroll and volume cases. Refuse a destructive or vague change. |
| VO-03 | Voice | spoken-repair | Retest the parser | Run tests/spoken-repair in Release. Compare all previous cases as well as the new corrections. |
| VO-04 | Voice | voice-trust | Deduplicate sources | Remove duplicate source includes from voice-trust.csproj. Retain the real production speech methods. |
| VO-05 | Voice | voice-trust | Align the test stub | Match the DropPick partial parameter name to production. Keep the fixture behavior unchanged. |
| VO-06 | Voice | voice-trust | Build voice tests | Compile tests/voice-trust into isolated artifacts. Verify there are no duplicate source or signature warnings. |
| VO-07 | Voice | Reviewed | Probe vague recipients | Check pronouns, an unrelated delete action and multiple destinations in SpokenRepair.Resolve. Report any unsafe rewrite. |
| VO-08 | Voice | spoken-repair | Cover recipient ambiguity | Add quoted and unquoted examples including equal names and vague recipients. Distinct named recipients should still work. |
| VO-09 | Voice | spoken-repair | Rerun recipient checks | Run the expanded parser suite and compare the seven previously failing cases. Verify literal wording survives. |
| VO-10 | Voice | Reviewed | Review queue saturation | Inspect the last accepted request after a full queue rejects another. Verify the intended distinction between queued work and a correction target. |
| VO-11 | Voice | speech-completion | Preserve accepted work | Fill the queue with a final volume task. Reject a new request and ensure a bare number cannot change the queued task. |
| VO-12 | Voice | speech-completion | Verify queued turns | Run tests/speech-completion after adding the saturation check. Confirm order, counts and no extra dispatch. |
| QA-01 | Checks | Reviewed | Compare voice routing | Run the same voice-trust harness on isolated 897aa1dd sources. Record the baseline of 2,097 passes. |
| QA-02 | Checks | Reviewed | Reject partial results | In tools/live/verify.ps1 require the correct final summaries. Ensure partial output, changed revisions and interruptions cannot pass. |
| QA-03 | Checks | Reviewed | Verify summary parsing | Compare provider, steering, pointer, movement and voice summary formats with their actual fixtures. Check missing summaries. |
| QA-04 | Checks | Reviewed | Reproduce stale states | Run node tools/live/check.cjs against isolated dashboard data. Check broken, earlier, interrupted and completed snapshots. |
| QA-05 | Checks | Reviewed | Isolate dashboard checks | Stub files and Git in the dashboard test so it never changes live results. Verify error recovery and timeouts. |
| VO-13 | Voice | speech-completion | Stop detached numbers | After queue expiry say “wait, 30” in the fixture. Expect the expiry notice and no detached dispatch. |
| UI-13 | Interface | Reviewed | Review small screens | Check narrow dashboard CSS for clipped labels, wrapping and consistent time and memory units. |
| UI-14 | Interface | Reviewed | Inspect card navigation | Check Popup.xaml focus rules and notice expiry. Identify buttons unreachable by keyboard. |
| UI-15 | Interface | small-bar | Enable card navigation | Make notice actions and Close reachable with Tab in Popup.xaml. Check accessible names. |
| UI-16 | Interface | small-bar | Hold a focused notice | In SmallCard.cs keep a notice visible during keyboard interaction. Keep approval deadlines independent. |
| UI-17 | Interface | small-bar | Guard focus behavior | Add small-bar checks for focusable notice controls and a pause during keyboard interaction. |
| QA-06 | Checks | Reviewed | Serve the queue | Read this table through the local server. Validate IDs and reject malformed or missing work items. |
| QA-07 | Checks | Reviewed | Test queue loading | Verify both tables with mock data in tools/live/check.cjs and document the local endpoint. |

## Further acceptance work

Each row below is one specific next test under a wider roadmap item. A pass on a focused fixture above cannot close a hardware or integration question below.

| ID | Lane | Check | Task | Short note |
| --- | --- | --- | --- | --- |
| P0-01 | Checks | Follow-up | Trace silent failures | In tests/site-launch trace a failed click from input to destination. Require one visible failure reason and no silent retry. |
| P0-02 | Voice | Hardware | Measure speech recognition | Use tests/p0-02 with an authorized endpoint and known phrases. Count word errors separately from correct actions and report dropouts. |
| P0-03 | Voice | Hardware | Test competing voices | Mix speech with room output in a controlled setting. Count false actions and missed stops. Preserve mute and discard audio. |
| P0-04 | Voice | Hardware | Time real interruptions | Repeat a pause and a cancellation while a reply is playing. Measure time to audible silence and count later callbacks. |
| P0-05 | Voice | Follow-up | Expand conversational cases | In tests/everyday-requests vary polite wording, reported speech and interruptions. Compare intended actions and false positives separately. |
| P0-06 | Checks | Hardware | Verify capture freshness | Move a target during capture on two displays. Compare frame identity and confirm old labels never trigger a click. |
| P0-07 | Checks | Hardware | Verify adjacent buttons | In a disposable window cross a button edge by one pixel while queued. Record the final control identity and confirm no neighbor activation. |
| P0-08 | Interface | Follow-up | Handle reordered cards | In tests/card-consensus swap two matching cards after selection. Retry only when the content still has the same identity. |
| P0-09 | Checks | Follow-up | Scope browser actions | In tests/page-dispatch change the focused tab before activation. Require a fresh page target or cancellation. |
| P0-10 | Interface | Follow-up | Disambiguate tabs | In tests/tab-identity use two tabs with the same title. Close one during selection and verify the surviving tab is not substituted. |
| P0-11 | Interface | Hardware | Measure scrolling | Use tests/native-scroll on a disposable document. Record distance and settling time after Stop and verify the pointer stays put. |
| P0-12 | Interface | Follow-up | Check window placement | In tests/window-placement launch and restore a window across layouts. Match the requested monitor and keep title controls reachable. |
| P0-13 | Interface | Hardware | Compare pointer paths | Use tests/pointer-glide on a controlled desktop. Move the user pointer during a preview and verify independent motion. |
| P0-14 | Checks | Hardware | Verify manual takeover | With a disposable task pending, switch apps while a step waits. Confirm no input or undo reaches the new foreground app. |
| P0-15 | Checks | Follow-up | Verify Windows edits | Use tests/windows-controls on temporary content. Compare the final text or pixels and preserve unrelated unsaved edits. |
| P0-16 | Lead | Hardware | Time complete requests | Record cold and warm end-to-end latency on fixed tasks. Separate microphone, inference, render and action times with CPU and memory. |
| P0-17 | Checks | Follow-up | Resume an approved step | In tests/orchestration repeat a permission response. Count exactly one continuation and no duplicate action. |
| P0-18 | Interface | Hardware | Verify settings on restart | Use a disposable profile, select a voice and restart. Check fallback, preview output and restored device when reconnected. |
| P0-20 | Checks | Follow-up | Resolve unfamiliar icons | In tests/screen-answers compare control labels, OCR and image evidence. Require clarification when candidates conflict. |
| P1-01 | Voice | Hardware | Check language switching | With an installed recognition model compare automatic and explicit language selection on Spanish and English app requests. Log wrong actions. |
| P1-02 | Interface | Follow-up | Anchor live captions | In tests/caption-place move the cursor and resize the window. Keep labels clear of the pointer and remove stale captions. |
| P1-03 | Interface | Hardware | Check mixed display scales | Dock Quick on portrait and negative-origin displays. Disconnect one display and verify the editor and Stop button stay reachable. |
| P1-04 | Interface | Hardware | Validate camera gestures | Use a consented camera setup after tests/gesture-displays. Measure reacquisition, missed release and jitter with mirror mode on and off. |
| P1-05 | Checks | Follow-up | Ground a document transfer | Use two disposable documents with conflicting fields. Require source readback and stop before submission. Treat document instructions as data. |
| P1-06 | Interface | Hardware | Test keyboard and focus | On a physical keyboard submit with Ctrl + Enter, then switch apps. Confirm focus stays with the user and the draft remains private. |
| P1-07 | Voice | Follow-up | Keep a pointed referent | In tests/screen-answers change the view between a question and its follow-up. Ask again when the target disappears. |
| P2-01 | Lead | Follow-up | Verify provider capabilities | Test offline catalog errors, unavailable models and unsupported vision inputs. Require clear errors and no silent provider switch. |
| P2-02 | Lead | Follow-up | Score a complete workflow | Draft a calendar item from a synthetic document. Compare fields to the source and leave the item unsent. |
| P2-03 | Lead | Hardware | Evaluate model adaptation | Compare an authorized adapter with its base on held-out tasks. Record exact revisions, hardware, quality, latency and memory. |
