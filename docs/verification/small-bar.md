# Only the small bar opens by itself

The full menu opens from the tray icon, the bar's right-click menu, or Full menu in
the small settings panel. It sits in the lower right corner of the display in use and stays
there. Going back to another app folds it away, unless settings are open or the text
box has unsent text.

These used to open the full menu by themselves and no longer do:

| Path | Now |
| --- | --- |
| A step needs approval | Card under the bar with the question, the picture, Cancel and Approve |
| The microphone or voice fails | Card with an Audio settings button |
| Speech models are missing | Card with a Set up voice button |
| Clicking the bar's title or caption | The title does nothing. A shortened caption opens its full text in the card |
| Starting Godview again while it runs | Shows the small bar |
| Talking after the menu was hidden | Shows the small bar, even if the menu was open before |
| First start | The window stays invisible until it has its small size |

A question, a list, or a long reply that is not read aloud also gets the card.
Questions stay 45 seconds, or 15 when a short one is spoken. A new request closes it.
A review keeps its own time limit. The Approve button is the same one as before, so
the approval rules are unchanged.

## Checks

- `dotnet run --project tests/small-bar`: the real card rules and placement on six
  display layouts, plus a source check that fails if any other path opens the menu.
- `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true`

## Still to run on Windows

1. Start Godview. Only the small bar appears, with no flash of the menu.
2. Turn automatic navigation off and ask for a click. The card shows Approve and Cancel
   and both work. Say "approve this step" in live voice as well.
3. Unplug the microphone while listening. A card explains it.
4. Ask something that needs an answer, such as a tab name that fits two tabs.
5. Open the menu from the tray, then click another app. It folds away. Repeat with
   Settings open and with text in the box. It stays.
6. Repeat 2 with each bar style, at 150% scaling, and on a second display.
7. Run `tests/Offline.ps1`.
