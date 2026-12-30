# Windows help verification

Ideas from the GODVIEW Knowledge guides, checked on Windows 11 build 26300 on 2026-12-30. Fixture windows ran on a private desktop.

## Why a window can't be used

`Desktop.Check` refuses exactly what it refused before. [WindowReason.cs](../../src/WindowReason.cs) only explains the refusal.

| State | Before | Now |
|---|---|---|
| No window | Choose an available app window first. | No app window is selected. |
| Hidden | same | That window is hidden. |
| Cloaked | same | It may be on another desktop. |
| Disabled | same | A dialog may be waiting for you. |
| Frozen | same | That app isn't responding. |
| Closed | same | That window has closed. |
| Godview's own | same | That's my own window. |
| Administrator | Godview cannot control elevated or protected apps. | That app is running as administrator. |
| Windows won't say | same | Windows won't let me check that app. |

Each message ends with a next step. `pwsh -NoProfile -File tests/window-reasons/WindowReasons.ps1` puts one real window into each state except the last two. Add `-Source <old src> -Report` to see the earlier messages. For 374 running processes, read only, the explanation agreed with the existing elevation check every time: 3 elevated and 106 that Windows would not let it inspect.

A minimized window is not refused by `Check`, because restoring it needs that. Reading it already says "Restore the target app before inspecting it." The minimized reason is used only when Windows also cloaks the window.

**Unproven:** a real administrator window, and a window really on another virtual desktop. Windows also cloaks suspended apps, so the message says "may". `Target` and `Windows` skip hidden and cloaked windows, so those reasons appear only for a window chosen earlier.
