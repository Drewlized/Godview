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

## The shortcut

New keys are registered with Windows before the old ones are given up. If another
program has them, the panel says so and the old keys keep working. If the saved keys are
taken at the next start, Godview uses Ctrl + Alt + F6, says so once, and keeps the saved
choice for the start after that.

## Checks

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
