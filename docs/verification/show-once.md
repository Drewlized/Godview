# Show me once

"Watch me do this", then the job, then "done" and a name. Later "do my report job" repeats it.

It is off until the person turns on "Learn jobs you show once" in Settings, under More. While it is off, "watch me do this" gets one sentence that says so, saved jobs stay in the file, and nothing else reacts.

## What is kept
- For each step: the app, the kind of control, its name, its id and a short plain name of the group around it. No positions, pictures or keys.
- Of a web page: the address without its query, without words that were searched for and without e-mail addresses.
- A mark of eight characters for the page or chat, and for the row around a button. It is made from the whole address or name with SHA-256 and shortened. It only tells another one apart. Somebody who has the file and guesses the exact address or name could confirm the guess.
- Typed words stay in memory until the person says "keep them". By default they are dropped and asked for each time.
- One file, `shown-jobs.bin`, encrypted for this Windows user. Logs get only step numbers and how a run ended. Files from before the marks still open.

## What is never kept
- Passwords, codes, payment details, private browser windows, protected apps, and anything while the sign says "Not looking". Such a part becomes one step that the person does.
- Pages of password managers and known banks, sign-in and checkout pages, a browser's own password and payment pages, and add-ons.
- Rows and longer buttons in apps for messages and mail, mail subjects, names of chats, tabs of a text editor, amounts, long numbers and e-mail addresses. Such a step becomes "choose the one you need in the list".
- Only Enter and nine Ctrl shortcuts are sampled, and letters only while Ctrl is down.

## What is said while it watches
- Any short sentence with private, password, "look away" or "don't record" pauses. "Don't save it", "throw it away" and the like end it and keep nothing. Unsure cases pause.
- While another app plays sound, a voice can only pause it, throw it away or stop. "Done" and "keep watching" then need the button on the sign. Starting to watch, running a job, going on with one and renaming one need a click.
- A name that isn't one to three plain words is asked about first, unless it was said as "call it ..." or at the start as "my ... job".

## Repeating
- A control must match by role and name, on the same site, and be the only match. In another group or row than the one that was shown, it asks first. If there is no match, the job stops and says what is missing.
- On another page of the site, or in another chat, it asks before it fills in anything, and a question about a lasting step says so. A harmless press is made without a question.
- Sending, deleting, finishing, creating, printing, archiving and other lasting steps ask every time. A yes covers one step in that window, page, control and choice of rows, and ends when the job stops for any reason. Paying is always left to the person.
- After a press on a web page it waits until the page looks different: up to 2.5 seconds, and up to 8 when the same button comes again or the press led to another page before. If nothing changed in those last two cases, it stops and says so.
- A ticked menu item is left ticked when it was shown that way.
- "Click the one to use, then say continue" does that step. It doesn't count it as done.
- "What should I put in" waits two minutes. "Wait" or "let me think" is not typed, and a request such as "open Spotify" is asked back. Words in quotes are typed as they are.
- Mouse or keyboard use by the person, "stop" and Esc end it at once. A step that may already have been done is never repeated unless the person says "try again". A deleted job doesn't go on.

## Limits
- The lists of banks, shops, message apps and words are lists. A page or app that isn't on them is watched like any other, so the sign and "look away" stay the way to keep something out.
- The names of ordinary buttons, folders and files are kept, also when they hold somebody's name.
- A page that changes something else, such as a clock or an advertisement, can look different before the next page is there.
- In a desktop app the wait after a press is at most one second, and only when the same button comes again.

## Automatic checks
- `dotnet run --project tests/show-once -c Release`: 2,153 checks of the rules, the recorder (with random jobs), the file and the player.
- `dotnet run --project tests/show-once-turn -c Release`: 362 checks of the real `JobTurn.cs` with stand-ins for the windows around it.
- Twenty of the rules above were taken out one at a time in a copy. Each time one of these checks failed.

`JobEyes.cs`, `JobWatch.cs`, `JobHands.cs` and `JobWindows.cs` need Windows. On Linux they only build.

## On Windows
`tests/show-once-windows/Trial.ps1` starts the real app on a disposable hosted computer. A separate program plays the person with a real mouse and keyboard. The last full run was on 30 December, before the rules of the review above were added:

| Way | Passed | Failed |
|---|---|---|
| `-OwnSession`, an ordinary account of its own | 138 | 4 |
| `-ThisAccount`, with the check for administrator programs switched off in the test build | 140 | 2 |

- Every failure was in part 3, finding a word in Notepad. The trial itself could not read the selected text after word wrap was switched, and once a window that was just closing was taken for a private one. Both are repaired, but not tried on Windows yet.
- Worked: Notepad's menus, a moved window, other words in a field, a name given late, taking over, folders and views in File Explorer, a switch in Settings, a browser form, going from Notepad to the browser, renaming and moving one, two and three files, dragging onto a folder, deleting with a question for each, three names, the question before sending, a button that is gone, two alike, and a private window and a password that were not learned.
- Not tried on Windows: everything added after the review, real message apps, real banks, other languages of Windows, and the person's own PC.
