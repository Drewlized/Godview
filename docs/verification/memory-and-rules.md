# Memory and rules

| Say or type | Result |
|---|---|
| "Remember that my project folder is GODVIEW-Workspace" | Saves a fact. "Open my project folder" then opens it. |
| "Always use Chrome", "from now on, call me Drew" | Saves a rule. |
| "What do you remember?", "what's my project folder?" | Shows it. It is not read aloud. |
| "Forget that", "forget my project folder" | Deletes one entry. |
| "Forget everything" | Asks for a click, then deletes all facts and rules. |
| "Turn off your memory", "turn on your memory" | Off: nothing new is kept and nothing kept is used. Entries stay, and can be shown and deleted. |

Settings, More, **Memory and rules**, shows every entry and can add, change, delete or clear them.

## What a saved entry can do

1. A browser rule chooses the browser for a website or search the person asked for. A browser named in the request wins.
2. A fact can stand in for "my ..." in a complete "open my ..." request. The result then passes every normal check.
3. The local model gets entries as background. Routing and planning get only the entries the request names. Online providers get nothing.

It has no other effect. Approval, stop and the checks before an action read the request itself, never a saved entry. As a second barrier, only three kinds of rule are kept: which app to use, how to answer, and what to call the person. Even those are refused when they mention approving, answering a question on screen, pressing something, stopping, sending, buying, deleting, installing or passwords. Both checks run when an entry is saved and again when it is read. "Always show file extensions" asks for a setting, so it goes on as a normal request.

With an online provider, "open my ..." uses a saved name only for something that opens on this PC without the model. Otherwise the request goes on in the person's own words.

## Who can save

- Typed words, and speech that matched the trained voice, save at once.
- Without a trained voice, "what do you remember?" shows its answer only after a click, and the local model gets no facts for the reply. A video could be asking.
- Without a trained voice, the card on the bar asks for a click. A "yes" in words is never enough, even from the trained voice. The question closes after 45 seconds, on "no", on stop and on the next request.
- The waiting question is an `OwnQuestion`, asked and answered like the ones about settings, so stop, a new request or another question closes its card.
- Text from the screen, model replies and resumed tasks never reach the code that saves.

Passwords, codes, keys and payment details are refused by word and by shape, also in Settings. The list of words can miss an unusual wording.

## Checks

`dotnet run --project tests/personal-memory` runs anywhere. With text files as arguments it lists every phrase that memory would take.

Windows still has to show: the card and its place, the Settings window, saving with Windows encryption, opening a folder, and opening a website in the chosen browser.
