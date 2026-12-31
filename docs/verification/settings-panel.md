# A small settings panel instead of the big menu

The bar's button, its right-click menu's Settings entry, the taskbar's Settings task and
"open your settings" open a small panel in the lower right corner. It closes on a click
elsewhere, on Esc, on the button, and when another request starts. The full menu is
still there, under More, in the tray and in the right-click menu.

| File | Job |
| --- | --- |
| `src/SettingsPages.cs` | Rows and pages, without any window. `ComingSettings` holds the rows that stay hidden until their feature is merged |
| `src/SettingsPanel.xaml(.cs)` | Draws the pages. `Layout` picks the short list or the side names |
| `src/SettingsPanelTurn.cs` | Connects each row to the same control or value the full menu uses, so nothing is stored twice |
| `src/OpenShortcut.cs` | The keys that open Godview |
| `src/AudioQuick.cs` | Microphone and sound in `audio.json`, leaving the rest of that file as it is |

## Looks and new abilities

| File | Job |
| --- | --- |
| `src/LookPicks.cs` | What can be chosen by its looks: `LookChoices.Orb`, `.Opening`, `.Menu`. A kind that nobody fills has no line |
| `src/SettingsTiles.cs` | Draws the looks as tiles. A picture is made when it comes into view, and only the one under the mouse or the keyboard moves |
| `src/AnswerLooks.cs` | Small pictures of the floating answer's styles |
| `src/NewAbilities.cs` | The page "New abilities". A part adds itself with one line and one plain sentence |

## Every setting in words

`src/OwnWords.cs` reads requests from the rows themselves, so a new row works in words without new code. `Words` on a
row are other names people say. `src/ChangeByVoice.cs` knows the natural ways, such as "talk quieter".
`src/OwnSettingsTurn.cs` runs both through the same rows as a click.

- A new ability asks before it goes on. "Yes" is enough, or the button on the card.
- "Keep listening" and "Act without asking each time" need the click. A spoken "yes" does not turn them on.
- The question waits in `WindowsOpen`, so a "yes" over another app's sound needs the click too.
- "Put it back" is about a setting only right after a change there. It leaves a setting alone that was changed since.
- Keys and online services are never set in words. The request opens their page.

## The shortcut

New keys are registered with Windows before the old ones are given up. If another
program has them, the panel says so and the old keys keep working. If the saved keys are
taken at the next start, Godview uses Ctrl + Alt + F6, says so once, and keeps the saved
choice for the start after that.

## Checks

- `dotnet run --project tests/own-words -- <built app folder>`: 267 checks. It reads the rows from the source, so a new row without words fails.
- `tests/settings-panel`: the real panel with stand-in settings. Needs Windows or Wine.
- `dotnet run --project tests/small-bar`: only the listed paths open the big menu.
- The whole app under Wine 9: every page, the shortcut (accepted, refused, taken by
  another program, taken at the next start), a preferences file from before this change,
  and an `audio.json` with other values in it. All other saved values stayed the same.

## Still to run on Windows

1. Open the panel from the bar on each display, and at 150% scaling. It sits in the
   lower right corner of the display that has the bar.
2. Click another app, then the desktop, then a full-screen app. The panel closes.
3. Open the Voice and Microphone lists. Choosing in them does not close the panel.
4. Say "open your voice settings", then "close it".
5. Change the shortcut to Win + Shift + S. Windows uses it, so the panel must say so.
6. With Narrator on, move through a page with Tab and the arrow keys.
