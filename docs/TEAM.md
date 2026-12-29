# Parallel development

Use individual GitHub accounts for contributions. People working on different computers each use their own clone. A shared chat snapshot supplies context only. Git carries the code and history.

~~~powershell
git clone https://github.com/Drewlized/Godview.git Godview
cd Godview
git switch -c speech/improve-recognition
~~~

For a second independent agent on the same computer, create another folder from main and open it in a separate chat.

~~~powershell
git worktree add ../Godview-browser -b browser/card-targeting main
~~~

Without write access, fork the repository on GitHub and push your branch to that fork. Use Drewlized/Godview as the pull request target. Before starting, fetch the latest main branch. Give each agent one work area. When done, run the offline checks, review the staged diff, push the branch with `git push -u origin HEAD` and open a pull request. Recheck after integrating changes. Keep the production desktop and credentials out of test runs.

| Area | Suggested ownership | Check |
| --- | --- | --- |
| Speech | Live.cs, Streaming.cs, Voice.cs | Pauses, noise, conflicting final transcripts, stop, repeated requests |
| Browser | PageLinks.cs, MediaDetails.cs, VisualCards.cs | Same-title cards, counts, menus, hot navigation, occlusion |
| Desktop | Scroll.cs, Desktop.cs, WindowControl.cs | Focus, takeover, two scrolling panes, restore and display changes |
| Inference | Brain.cs, ModelSafety.cs, LivePlanner.cs | Cold start, peak memory, stale requests, CPU fallback |
| Interface | Popup.xaml, Preferences.cs | Model availability, text fit, keyboard access, input indicators |

Have one integrator own Popup.cs and Verify.cs at a time. Never let two testers issue desktop input in the same user session. Each pull request should identify the exact commit, files, test conditions, failures and remaining uncertainty.

## Starter request for another agent

> Open this local Godview repository. Read README.md and docs/STATUS.md. Inspect the assigned area and reproduce one failure before changing code. Work on your own branch. Keep the existing interface, settings and technical identifiers intact. Use synthetic or disposable fixtures, avoid live accounts, and never publish personal data. Run tests/Offline.ps1 and the relevant integration checks. Report before and after evidence, limitations and changed files in a pull request.
