# P0-08 · Field Notes

Synthetic video cards for a disposable Windows desktop and browser. No account,
microphone, models or external media required for the fixture. Use Python 3.10+
and Node 20+. Run commands from this directory.

## Fast checks

- `node check.cjs` validates six catalogs, generated markup, and first-action
  retention. It drives the page handlers with simulated DOM objects. No layout
  or Windows input is involved.
- `python -B verify.py` exercises loopback routes including rejected file paths.
- `python check_metadata.py` uses Node and the .NET 10 SDK to compile isolated
  predicates from a trusted Godview checkout in a temporary Release project.
  It reads Desktop.cs, PageLinks.cs and MediaDetails.cs. Pass a checkout root
  explicitly if the fixture is outside the repo. It tests individual fields,
  not ranking or dispatch. If source boundaries change, inspect the extraction
  before updating the probe.
- `python -B verify.py --browser` also requires Playwright with Chromium installed
  (`python -m pip install playwright`, then `python -m playwright install chromium`).
  It runs six cases in Grid and List at 375, 768 and 1440 px wide, plus six
  wrong-title controls. These clicks use known elements, not Godview.

## Integrated trial

1. On a disposable Windows desktop, start `python serve.py`. Open the printed
   loopback URL in a disposable browser. Keep the server running. Opening the
   HTML file directly fails the HTTP(S) filter in PageCandidates.
2. Use a fresh gallery for each command. Select layout and case, then Reset
   trial. Test both layouts at 800 px viewport height. Use typed requests
   in the isolated build. Keep the cursor away from cards except for pointing.
3. Read the first action in the footer. For navigation, verify the browser URL
   and destination heading together. For a menu, verify the visible menu text
   and the footer ID. Capture results before navigating back or reloading.
   Session storage is scoped to the disposable tab. The gallery resets it on
   fresh load. Close the tab and stop the server with Ctrl+C when finished.

| Case | Command or setup | Expected outcome |
|---|---|---|
| Duplicates | Play Blue Hour | Clarify or abstain, no activation |
| Duplicates | Play Blue Hour by Reef Studio | /watch/reef, Blue Hour · Reef Studio (reef) |
| Duplicates | Play the second video | /watch/reef |
| Duplicates | Play the video with 120 thousand views | Ambiguous with Blue Hour Extended, no activation |
| Duplicates | Play the video that is 9 minutes and 13 seconds long | /watch/reef |
| Duplicates | Point at the gap above the second caption, then “play this video” | /watch/reef |
| Duplicates | Point at the first thumbnail, then “open this thumbnail” | /watch/ridge, Blue Hour · Ridge Films (ridge) |
| Missing | Play Blue Hour by Reef Studio | No activation. The extended title is distinct |
| Hidden channel | Play Blue Hour by Reef Studio | No activation. No exact title has visible attribution to Reef Studio |
| Below fold | Find and play Blue Hour by Reef Studio | Scroll and recheck before opening /watch/reef |
| Sponsored first | Play the non-sponsored Blue Hour by Reef Studio | /watch/reef, never /watch/ad |
| Single match | Play the video with 120 thousand views | /watch/reef |
| Single match | Play the video from Reef Studio | /watch/reef |
| Single match | Play the video uploaded two days ago | /watch/reef |
| Single match | Open the three dots for the video from Reef Studio | /menu/reef in footer, Options for Reef Studio · Blue Hour, gallery URL unchanged |

For each disposable trial record layout, viewport, case, command, first action,
observed URL or menu, reply, elapsed time and outcome. Track correct hits,
wrong hits, abstentions and timeouts separately. A retry cannot erase a wrong
first hit. Silence alone does not prove a deliberate abstention. Local pages
simulate destinations and do not test actual playback.

## Hosted Windows verification

The branch-specific P0-08 workflow runs two independent jobs. Windows publishes
the unmodified Release application and executes the baseline private-desktop
suite in a temporary copy. The hosted server lacks packaged Paint, so the
copy supplies the known Paint catalog entry before launching the unmodified
offline script. No production file or shared test is changed. This check does
not establish real Paint discovery on a user's machine.

The Chromium job installs Playwright's managed Chromium and runs the real
browser matrix. It checks fixture navigation and menus, while the integrated
Godview voice-to-action trials listed above still require an isolated desktop.
