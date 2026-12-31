# Windows shortcut audit · 2026-12-31

[Catalog from PR #40](https://github.com/Drewlized/Godview/blob/9ff02bd4a0f9dd67fa988005c6d4ebcc97be03a1/src/shortcuts.tsv) · 238 entries · 206 correct · 3 wrong · 29 not found

The line number identifies the original TSV row. Each link goes to the maker’s documentation checked for that entry. A replacement source is used when the catalog link was outdated or a more specific reference was needed.

- **correct** means the maker documents the key for the named action in the indicated context. For new tabs this verifies creation only. Voice phrases, current state and focus still need separate checks.
- **wrong** means the maker assigns a different action, explicitly excludes the platform or documents a conflicting mapping. The correction is in the same row.
- **not found** means the mapping could not be established from maker help. It may still work. Do not rely on it without further evidence.

Scope covers Windows and web defaults with US key names. Shortcuts vary with focus, remapping, layout, version and user settings. A toggle alone cannot guarantee a desired final state. Do not dispatch an ambiguous command. Always ask before deleting, sending, buying or handling passwords. This document grants no permission to act and makes no changes to the app.

The check compared catalog actions with public documentation. No live app, website, account, keyboard dispatch, speech or focus tests were performed. Run `python tests/shortcut-audit/check.py /path/to/pr40/src/shortcuts.tsv` from the repository root with the linked catalog to check coverage and report structure.

| TSV line | Target | Action | Proposed keys | Verdict | Correction or limit | Maker |
|---:|---|---|---|---|---|---|
| 2 | Chrome | Open a blank tab | `Ctrl+T` | correct | New tab. Content depends on browser settings. | [Help](https://support.google.com/chrome/answer/157179) |
| 3 | Chrome | Select the address bar | `Ctrl+L` | correct |  | [Help](https://support.google.com/chrome/answer/157179) |
| 4 | Chrome | Find text on this page | `Ctrl+F` | correct |  | [Help](https://support.google.com/chrome/answer/157179) |
| 5 | Chrome | Toggle full screen | `F11` | correct |  | [Help](https://support.google.com/chrome/answer/157179) |
| 6 | Chrome | Close the current tab | `Ctrl+W` | correct |  | [Help](https://support.google.com/chrome/answer/157179) |
| 7 | Edge | Open a blank tab | `Ctrl+T` | correct | New tab. Content depends on browser settings. | [Help](https://support.microsoft.com/en-us/help/4531783/microsoft-edge-keyboard-shortcuts) |
| 8 | Edge | Select the address bar | `Ctrl+L` | correct |  | [Help](https://support.microsoft.com/en-us/help/4531783/microsoft-edge-keyboard-shortcuts) |
| 9 | Edge | Find text on this page | `Ctrl+F` | correct |  | [Help](https://support.microsoft.com/en-us/help/4531783/microsoft-edge-keyboard-shortcuts) |
| 10 | Edge | Toggle full screen | `F11` | correct |  | [Help](https://support.microsoft.com/en-us/help/4531783/microsoft-edge-keyboard-shortcuts) |
| 11 | Edge | Close the current tab | `Ctrl+W` | correct |  | [Help](https://support.microsoft.com/en-us/help/4531783/microsoft-edge-keyboard-shortcuts) |
| 12 | Firefox | Open a blank tab | `Ctrl+T` | correct | New tab. Content depends on browser settings. | [Help](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-perform-firefox-tasks-quickly) |
| 13 | Firefox | Select the address bar | `Ctrl+L` | correct |  | [Help](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-perform-firefox-tasks-quickly) |
| 14 | Firefox | Find text on this page | `Ctrl+F` | correct |  | [Help](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-perform-firefox-tasks-quickly) |
| 15 | Firefox | Toggle full screen | `F11` | correct |  | [Help](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-perform-firefox-tasks-quickly) |
| 16 | Firefox | Close the current tab | `Ctrl+W` | correct |  | [Help](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-perform-firefox-tasks-quickly) |
| 17 | Opera | Open a blank tab | `Ctrl+T` | correct | New tab. Content depends on browser settings. | [Help](https://help.opera.com/en/latest/shortcuts/) |
| 18 | Opera | Select the address bar | `Ctrl+L` | correct |  | [Help](https://help.opera.com/en/latest/shortcuts/) |
| 19 | Opera | Find text on this page | `Ctrl+F` | correct |  | [Help](https://help.opera.com/en/latest/shortcuts/) |
| 20 | Opera | Toggle full screen | `F11` | not found | F11 enters full screen. Could not verify exit with the same key. | [Help](https://help.opera.com/en/latest/shortcuts/) |
| 21 | Opera | Close the current tab | `Ctrl+W` | correct |  | [Help](https://help.opera.com/en/latest/shortcuts/) |
| 22 | File Explorer | Search the folder | `Ctrl+E` | correct |  | [Help](https://support.microsoft.com/en-us/help/12445/windows-keyboard-shortcuts) |
| 23 | File Explorer | Move to the parent folder | `Alt+Up` | correct |  | [Help](https://support.microsoft.com/en-us/help/12445/windows-keyboard-shortcuts) |
| 24 | File Explorer | Create a folder | `Ctrl+Shift+N` | correct |  | [Help](https://support.microsoft.com/en-us/help/12445/windows-keyboard-shortcuts) |
| 25 | File Explorer | Remove selected files | `Delete` | correct | May move files to the Recycle Bin. Always ask first. | [Help](https://support.microsoft.com/en-us/help/12445/windows-keyboard-shortcuts) |
| 26 | Windows Settings | Go back one page | `Backspace` | correct |  | [Help](https://support.microsoft.com/en-us/help/12445/windows-keyboard-shortcuts) |
| 27 | Windows Settings | Move focus forward | `Tab` | correct |  | [Help](https://support.microsoft.com/en-us/help/12445/windows-keyboard-shortcuts) |
| 28 | Windows Settings | Move focus backward | `Shift+Tab` | correct |  | [Help](https://support.microsoft.com/en-us/help/12445/windows-keyboard-shortcuts) |
| 29 | Calculator | Use standard mode | `Alt+1` | not found | The supplied app guide now redirects to general Windows help. No app-specific binding located. | [Help](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows) |
| 30 | Calculator | Use scientific mode | `Alt+2` | not found | The supplied app guide now redirects to general Windows help. No app-specific binding located. | [Help](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows) |
| 31 | Calculator | Toggle calculation history | `Ctrl+H` | not found | The supplied app guide now redirects to general Windows help. No app-specific binding located. | [Help](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows) |
| 32 | Paint | Toggle the ruler | `Ctrl+R` | not found | The supplied app guide now redirects to general Windows help. No app-specific binding located. | [Help](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows) |
| 33 | Paint | Toggle grid lines | `Ctrl+G` | not found | The supplied app guide now redirects to general Windows help. No app-specific binding located. | [Help](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows) |
| 34 | Paint | Open image properties | `Ctrl+E` | not found | The supplied app guide now redirects to general Windows help. No app-specific binding located. | [Help](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows) |
| 35 | Microsoft Photos | View the next photo | `Right` | not found | The supplied app guide now redirects to general Windows help. No app-specific binding located. | [Help](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows) |
| 36 | Microsoft Photos | View the preceding photo | `Left` | not found | The supplied app guide now redirects to general Windows help. No app-specific binding located. | [Help](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows) |
| 37 | Microsoft Photos | Toggle video playback | `Space` | not found | The supplied app guide now redirects to general Windows help. No app-specific binding located. | [Help](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows) |
| 38 | Sticky Notes | Start a note | `Ctrl+N` | correct |  | [Help](https://support.microsoft.com/en-us/accessibility/windows/stickynotes/keyboard-shortcuts-for-sticky-notes) |
| 39 | Sticky Notes | Show the list of notes | `Ctrl+H` | correct | Moves focus to the list. | [Help](https://support.microsoft.com/en-us/accessibility/windows/stickynotes/keyboard-shortcuts-for-sticky-notes) |
| 40 | Sticky Notes | Delete this note | `Ctrl+D` | correct |  | [Help](https://support.microsoft.com/en-us/accessibility/windows/stickynotes/keyboard-shortcuts-for-sticky-notes) |
| 41 | Snipping Tool | Start a capture | `Ctrl+N` | not found | Ctrl+N unconfirmed. Microsoft documents Alt+N in the tool for another snip in the same mode, or Win+Shift+S for the capture overlay. | [Help](https://support.microsoft.com/en-us/windows/use-snipping-tool-to-capture-screenshots-00246869-1843-655f-f220-97299b865f6b) |
| 42 | Snipping Tool | Copy the capture | `Ctrl+C` | correct |  | [Help](https://support.microsoft.com/en-us/windows/use-snipping-tool-to-capture-screenshots-00246869-1843-655f-f220-97299b865f6b) |
| 43 | Snipping Tool | Save the capture | `Ctrl+S` | correct |  | [Help](https://support.microsoft.com/en-us/windows/use-snipping-tool-to-capture-screenshots-00246869-1843-655f-f220-97299b865f6b) |
| 44 | Word | Toggle bold | `Ctrl+B` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-word-95ef89dd-7142-4b50-afb2-f762f663ceb2) |
| 45 | Word | Toggle italics | `Ctrl+I` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-word-95ef89dd-7142-4b50-afb2-f762f663ceb2) |
| 46 | Word | Toggle underline | `Ctrl+U` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-word-95ef89dd-7142-4b50-afb2-f762f663ceb2) |
| 47 | Word | Find text | `Ctrl+F` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-word-95ef89dd-7142-4b50-afb2-f762f663ceb2) |
| 48 | Excel | Open cell formatting | `Ctrl+1` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-excel-1798d9d5-842a-42b8-9c99-9b7213f0040f) |
| 49 | Excel | Move to the next sheet | `Ctrl+PageDown` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-excel-1798d9d5-842a-42b8-9c99-9b7213f0040f) |
| 50 | Excel | Move to the previous sheet | `Ctrl+PageUp` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-excel-1798d9d5-842a-42b8-9c99-9b7213f0040f) |
| 51 | Excel | Find text | `Ctrl+F` | correct |  | [Help](https://support.microsoft.com/en-gb/excel/get-started/find-or-replace-text-and-numbers-on-a-worksheet) |
| 52 | PowerPoint | Advance one animation or slide | `Right` | correct |  | [Help](https://support.microsoft.com/en-us/topic/use-keyboard-shortcuts-to-deliver-powerpoint-presentations-1524ffce-bd2a-45f4-9a7f-f18b992b93a0) |
| 53 | PowerPoint | Step back one animation or slide | `Left` | correct |  | [Help](https://support.microsoft.com/en-us/topic/use-keyboard-shortcuts-to-deliver-powerpoint-presentations-1524ffce-bd2a-45f4-9a7f-f18b992b93a0) |
| 54 | PowerPoint | End the presentation | `Esc` | correct |  | [Help](https://support.microsoft.com/en-us/topic/use-keyboard-shortcuts-to-deliver-powerpoint-presentations-1524ffce-bd2a-45f4-9a7f-f18b992b93a0) |
| 55 | PowerPoint | Present from the first slide | `F5` | correct |  | [Help](https://support.microsoft.com/en-us/topic/use-keyboard-shortcuts-to-deliver-powerpoint-presentations-1524ffce-bd2a-45f4-9a7f-f18b992b93a0) |
| 56 | Outlook | Open a reply | `Ctrl+R` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-for-outlook-3cdeb221-7ae5-4c1d-8c1d-9e63216c1efd) |
| 57 | Outlook | Open a group reply | `Ctrl+Shift+R` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-for-outlook-3cdeb221-7ae5-4c1d-8c1d-9e63216c1efd) |
| 58 | Outlook | Send this draft | `Ctrl+Enter` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-for-outlook-3cdeb221-7ae5-4c1d-8c1d-9e63216c1efd) |
| 59 | Outlook | Start an email | `Ctrl+Shift+M` | correct | Classic Outlook. | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-for-outlook-3cdeb221-7ae5-4c1d-8c1d-9e63216c1efd) |
| 60 | OneNote | Toggle bold | `Ctrl+B` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-onenote-44b8b3f4-c274-4bcc-a089-e80fdcc87950) |
| 61 | OneNote | Toggle italics | `Ctrl+I` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-onenote-44b8b3f4-c274-4bcc-a089-e80fdcc87950) |
| 62 | OneNote | Toggle underline | `Ctrl+U` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-onenote-44b8b3f4-c274-4bcc-a089-e80fdcc87950) |
| 63 | OneNote | Start another page | `Ctrl+N` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-onenote-44b8b3f4-c274-4bcc-a089-e80fdcc87950) |
| 64 | Teams | Toggle microphone | `Ctrl+Shift+M` | correct |  | [Help](https://support.microsoft.com/office/2e8e2a70-e8d8-4a19-949b-4c36dd5292d2) |
| 65 | Teams | Toggle camera | `Ctrl+Shift+O` | correct |  | [Help](https://support.microsoft.com/office/2e8e2a70-e8d8-4a19-949b-4c36dd5292d2) |
| 66 | Teams | Leave the call | `Ctrl+Shift+H` | correct |  | [Help](https://support.microsoft.com/office/2e8e2a70-e8d8-4a19-949b-4c36dd5292d2) |
| 67 | Teams | Go to search | `Ctrl+E` | correct |  | [Help](https://support.microsoft.com/office/2e8e2a70-e8d8-4a19-949b-4c36dd5292d2) |
| 68 | Zoom Workplace | Toggle microphone | `Alt+A` | correct |  | [Help](https://support.zoom.com/hc/en/article?id=zm_kb&sysparm_article=KB0067050) |
| 69 | Zoom Workplace | Toggle camera | `Alt+V` | correct |  | [Help](https://support.zoom.com/hc/en/article?id=zm_kb&sysparm_article=KB0067050) |
| 70 | Zoom Workplace | Raise or lower hand | `Alt+Y` | correct |  | [Help](https://support.zoom.com/hc/en/article?id=zm_kb&sysparm_article=KB0067050) |
| 71 | Zoom Workplace | Open leave options | `Alt+Q` | correct |  | [Help](https://support.zoom.com/hc/en/article?id=zm_kb&sysparm_article=KB0067050) |
| 72 | Spotify | Toggle playback | `Space` | correct |  | [Help](https://support.spotify.com/us/article/Keyboard-shortcuts/) |
| 73 | Spotify | Skip forward one track | `Ctrl+Right` | not found | The official list does not establish this track binding. Its plain arrow entries concern navigation. | [Help](https://support.spotify.com/us/article/Keyboard-shortcuts/) |
| 74 | Spotify | Restart or go back a track | `Ctrl+Left` | not found | The official list does not establish this track binding. Its plain arrow entries concern navigation. | [Help](https://support.spotify.com/us/article/Keyboard-shortcuts/) |
| 75 | Spotify | Search music | `Ctrl+K` | correct |  | [Help](https://support.spotify.com/us/article/Keyboard-shortcuts/) |
| 76 | Discord | Jump to a conversation | `Ctrl+K` | correct | Opens the conversation chooser. No destination is implied. | [Help](https://support.discord.com/hc/en-us/articles/225977308) |
| 77 | Discord | Search messages | `Ctrl+F` | correct |  | [Help](https://support.discord.com/hc/en-us/articles/115000468588-How-to-Use-Search-on-Discord) |
| 78 | Discord | Move to the next channel | `Alt+Down` | correct |  | [Help](https://support.discord.com/hc/en-us/articles/225977308) |
| 79 | Slack | Jump to a conversation | `Ctrl+K` | correct |  | [Help](https://slack.com/help/articles/201374536-Slack-keyboard-shortcuts) |
| 80 | Slack | View unread messages | `Ctrl+Shift+A` | correct |  | [Help](https://slack.com/help/articles/201374536-Slack-keyboard-shortcuts) |
| 81 | Slack | Move to the previous conversation | `Alt+Up` | correct | Previous sidebar item, not necessarily the last visit. | [Help](https://slack.com/help/articles/201374536-Slack-keyboard-shortcuts) |
| 82 | Adobe Acrobat Reader | Find text | `Ctrl+F` | correct |  | [Help](https://helpx.adobe.com/acrobat/using/keyboard-shortcuts.html) |
| 83 | Adobe Acrobat Reader | Toggle full screen | `Ctrl+L` | correct |  | [Help](https://helpx.adobe.com/acrobat/desktop/view-and-navigate-pdfs/change-how-pdfs-are-displayed/viewing-pdfs-viewing-preferences.html) |
| 84 | Adobe Acrobat Reader | Fit the page | `Ctrl+0` | not found | Could not substantiate fit-page in the Acrobat shortcut list. | [Help](https://helpx.adobe.com/acrobat/using/keyboard-shortcuts.html) |
| 85 | Photoshop | Start a document | `Ctrl+N` | not found | Adobe’s Photoshop shortcut PDF did not establish this document command. | [Help](https://helpx.adobe.com/content/dam/help/en/photoshop/using/default-keyboard-shortcuts/photoshop-keyboard-shortcuts.pdf) |
| 86 | Photoshop | Browse for a document | `Ctrl+O` | not found | Adobe’s Photoshop shortcut PDF did not establish this document command. | [Help](https://helpx.adobe.com/content/dam/help/en/photoshop/using/default-keyboard-shortcuts/photoshop-keyboard-shortcuts.pdf) |
| 87 | Photoshop | Undo an edit | `Ctrl+Z` | correct |  | [Help](https://helpx.adobe.com/content/dam/help/en/photoshop/using/default-keyboard-shortcuts/photoshop-keyboard-shortcuts.pdf) |
| 88 | Illustrator | Start a document | `Ctrl+N` | correct |  | [Help](https://helpx.adobe.com/illustrator/using/default-keyboard-shortcuts.html) |
| 89 | Illustrator | Browse for a document | `Ctrl+O` | correct |  | [Help](https://helpx.adobe.com/illustrator/using/default-keyboard-shortcuts.html) |
| 90 | Illustrator | Undo an edit | `Ctrl+Z` | correct |  | [Help](https://helpx.adobe.com/illustrator/using/default-keyboard-shortcuts.html) |
| 91 | InDesign | Start a document | `Ctrl+N` | not found | Could not establish this command in the InDesign shortcut tables. | [Help](https://helpx.adobe.com/indesign/using/default-keyboard-shortcuts.html) |
| 92 | InDesign | Browse for a document | `Ctrl+O` | not found | Could not establish this command in the InDesign shortcut tables. | [Help](https://helpx.adobe.com/indesign/using/default-keyboard-shortcuts.html) |
| 93 | InDesign | Undo an edit | `Ctrl+Z` | not found | Could not establish this command in the InDesign shortcut tables. | [Help](https://helpx.adobe.com/indesign/using/default-keyboard-shortcuts.html) |
| 94 | Premiere Pro | Toggle playback | `Space` | correct |  | [Help](https://helpx.adobe.com/premiere/desktop/get-started/set-up-accessibility-features/navigate-premiere-using-the-keyboard.html) |
| 95 | Premiere Pro | Mark the beginning | `I` | correct |  | [Help](https://helpx.adobe.com/premiere-pro/using/default-keyboard-shortcuts-cc.html) |
| 96 | Premiere Pro | Mark the end | `O` | correct |  | [Help](https://helpx.adobe.com/premiere-pro/using/default-keyboard-shortcuts-cc.html) |
| 97 | After Effects | Open composition settings | `Ctrl+K` | correct |  | [Help](https://helpx.adobe.com/after-effects/using/keyboard-shortcuts-reference.html) |
| 98 | After Effects | Create a composition | `Ctrl+N` | correct |  | [Help](https://helpx.adobe.com/after-effects/using/keyboard-shortcuts-reference.html) |
| 99 | After Effects | Import a file | `Ctrl+I` | correct |  | [Help](https://helpx.adobe.com/after-effects/using/keyboard-shortcuts-reference.html) |
| 100 | Blender | Search commands | `F3` | correct | Blender 3.0 default keymap.  | [Help](https://docs.blender.org/manual/en/3.0/interface/keymap/blender_default.html) |
| 101 | Blender | Render the current frame | `F12` | correct | Blender 3.0 default keymap.  | [Help](https://docs.blender.org/manual/en/3.0/interface/keymap/blender_default.html) |
| 102 | Blender | Toggle animation playback | `Space` | correct | Blender 3.0 default keymap. Only with Spacebar configured for Play. | [Help](https://docs.blender.org/manual/en/3.0/interface/keymap/blender_default.html) |
| 103 | GIMP | Start a document | `Ctrl+N` | correct |  | [Help](https://docs.gimp.org/3.0/pdf/gimp-keys-en.pdf) |
| 104 | GIMP | Browse for a document | `Ctrl+O` | correct |  | [Help](https://docs.gimp.org/3.0/pdf/gimp-keys-en.pdf) |
| 105 | GIMP | Undo an edit | `Ctrl+Z` | correct |  | [Help](https://docs.gimp.org/3.0/pdf/gimp-keys-en.pdf) |
| 106 | DaVinci Resolve 15 | Toggle playback | `Space` | correct | Version 15 guide. The catalog PDF identifies itself as version 11. | [Help](https://documents.blackmagicdesign.com/UserManuals/DaVinci-Resolve-15-Advanced-Editing.pdf#page=25) |
| 107 | DaVinci Resolve 15 | Mark the beginning | `I` | correct | Version 15 guide. The catalog PDF identifies itself as version 11. | [Help](https://documents.blackmagicdesign.com/UserManuals/DaVinci-Resolve-15-Definitive-Guide.pdf#page=78) |
| 108 | DaVinci Resolve 15 | Mark the end | `O` | correct | Version 15 guide. The catalog PDF identifies itself as version 11. | [Help](https://documents.blackmagicdesign.com/UserManuals/DaVinci-Resolve-15-Definitive-Guide.pdf#page=78) |
| 109 | VLC | Toggle playback | `Space` | correct |  | [Help](https://docs.videolan.me/vlc-user/desktop/3.0/en/basic/hotkeys.html) |
| 110 | VLC | Toggle full screen | `F` | correct |  | [Help](https://docs.videolan.me/vlc-user/desktop/3.0/en/basic/hotkeys.html) |
| 111 | VLC | Skip to the next item | `N` | correct |  | [Help](https://docs.videolan.me/vlc-user/desktop/3.0/en/basic/hotkeys.html) |
| 112 | VLC | Return to the previous item | `P` | correct |  | [Help](https://docs.videolan.me/vlc-user/desktop/3.0/en/basic/hotkeys.html) |
| 113 | Visual Studio Code | Find text | `Ctrl+F` | correct |  | [Help](https://code.visualstudio.com/shortcuts/keyboard-shortcuts-windows.pdf) |
| 114 | Visual Studio Code | Find a file | `Ctrl+P` | correct |  | [Help](https://code.visualstudio.com/shortcuts/keyboard-shortcuts-windows.pdf) |
| 115 | Visual Studio Code | Search commands | `Ctrl+Shift+P` | correct |  | [Help](https://code.visualstudio.com/shortcuts/keyboard-shortcuts-windows.pdf) |
| 116 | Visual Studio Code | Search files | `Ctrl+Shift+F` | correct |  | [Help](https://code.visualstudio.com/shortcuts/keyboard-shortcuts-windows.pdf) |
| 117 | Visual Studio | Find text | `Ctrl+F` | correct |  | [Help](https://learn.microsoft.com/en-us/visualstudio/ide/default-keyboard-shortcuts-in-visual-studio) |
| 118 | Visual Studio | Search files | `Ctrl+Shift+F` | correct |  | [Help](https://learn.microsoft.com/en-us/visualstudio/ide/default-keyboard-shortcuts-in-visual-studio) |
| 119 | Visual Studio | Jump to definition | `F12` | correct |  | [Help](https://learn.microsoft.com/en-us/visualstudio/ide/default-keyboard-shortcuts-in-visual-studio) |
| 120 | Windows Terminal | Start a terminal tab | `Ctrl+Shift+T` | correct |  | [Help](https://learn.microsoft.com/en-us/windows/terminal/customize-settings/actions) |
| 121 | Windows Terminal | Search terminal output | `Ctrl+Shift+F` | correct |  | [Help](https://learn.microsoft.com/en-us/windows/terminal/customize-settings/actions) |
| 122 | Windows Terminal | Close the active pane | `Ctrl+Shift+W` | correct |  | [Help](https://learn.microsoft.com/en-us/windows/terminal/customize-settings/actions) |
| 123 | Thunderbird | Open a reply | `Ctrl+R` | correct |  | [Help](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-thunderbird) |
| 124 | Thunderbird | Open a group reply | `Ctrl+Shift+R` | correct |  | [Help](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-thunderbird) |
| 125 | Thunderbird | Send this draft | `Ctrl+Enter` | correct |  | [Help](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-thunderbird) |
| 126 | Thunderbird | Start an email | `Ctrl+M` | correct |  | [Help](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-thunderbird) |
| 127 | LibreOffice Writer | Find text | `Ctrl+F` | correct |  | [Help](https://help.libreoffice.org/latest/en-US/text/shared/04/01010000.html) |
| 128 | LibreOffice Writer | Browse for a file | `Ctrl+O` | correct |  | [Help](https://help.libreoffice.org/latest/en-US/text/shared/04/01010000.html) |
| 129 | LibreOffice Writer | Open help | `F1` | correct |  | [Help](https://help.libreoffice.org/latest/en-US/text/shared/04/01010000.html) |
| 130 | LibreOffice Calc | Find text | `Ctrl+F` | correct |  | [Help](https://help.libreoffice.org/latest/en-US/text/shared/04/01010000.html) |
| 131 | LibreOffice Calc | Browse for a file | `Ctrl+O` | correct |  | [Help](https://help.libreoffice.org/latest/en-US/text/shared/04/01010000.html) |
| 132 | LibreOffice Calc | Open help | `F1` | correct |  | [Help](https://help.libreoffice.org/latest/en-US/text/shared/04/01010000.html) |
| 133 | LibreOffice Impress | Find text | `Ctrl+F` | correct |  | [Help](https://help.libreoffice.org/latest/en-US/text/shared/04/01010000.html) |
| 134 | LibreOffice Impress | Browse for a file | `Ctrl+O` | correct |  | [Help](https://help.libreoffice.org/latest/en-US/text/shared/04/01010000.html) |
| 135 | LibreOffice Impress | Open help | `F1` | correct |  | [Help](https://help.libreoffice.org/latest/en-US/text/shared/04/01010000.html) |
| 136 | Notepad++ | Find text | `Ctrl+F` | correct |  | [Help](https://npp-user-manual.org/docs/searching/) |
| 137 | Notepad++ | Open replacement options | `Ctrl+H` | correct |  | [Help](https://npp-user-manual.org/docs/searching/) |
| 138 | Notepad++ | Jump to a line | `Ctrl+G` | not found | The Go To dialog is described without this binding. | [Help](https://npp-user-manual.org/docs/searching/) |
| 139 | Audacity | Toggle pause | `P` | correct |  | [Help](https://manual.audacityteam.org/man/keyboard_shortcut_reference.html) |
| 140 | Audacity | Start or end playback | `Space` | correct | Can stop recording during capture. Check mode first. | [Help](https://manual.audacityteam.org/man/keyboard_shortcut_reference.html) |
| 141 | Audacity | Zoom in | `Ctrl+1` | correct |  | [Help](https://manual.audacityteam.org/man/keyboard_shortcut_reference.html) |
| 142 | YouTube | Toggle playback | `K` | correct |  | [Help](https://support.google.com/youtube/answer/7631406) |
| 143 | YouTube | Toggle full screen | `F` | correct |  | [Help](https://support.google.com/youtube/answer/7631406) |
| 144 | YouTube | Skip to the next video | `Shift+N` | correct |  | [Help](https://support.google.com/youtube/answer/7631406) |
| 145 | YouTube | Toggle sound | `M` | correct |  | [Help](https://support.google.com/youtube/answer/7631406) |
| 146 | YouTube | Focus search | `Slash` | correct |  | [Help](https://support.google.com/youtube/answer/7631406) |
| 147 | YouTube | Toggle captions | `C` | correct |  | [Help](https://support.google.com/youtube/answer/7631406) |
| 148 | Gmail | Focus mail search | `Slash` | correct | Enable Gmail shortcuts. | [Help](https://support.google.com/mail/answer/6594) |
| 149 | Gmail | Start a reply | `R` | correct | Enable Gmail shortcuts. | [Help](https://support.google.com/mail/answer/6594) |
| 150 | Gmail | Start an email | `C` | correct | Enable Gmail shortcuts. | [Help](https://support.google.com/mail/answer/6594) |
| 151 | Gmail | Send this draft | `Ctrl+Enter` | correct |  | [Help](https://support.google.com/mail/answer/6594) |
| 152 | Google Meet | Toggle microphone | `Ctrl+D` | correct |  | [Help](https://support.google.com/a/users/answer/9896256) |
| 153 | Google Meet | Toggle video | `Ctrl+E` | correct |  | [Help](https://support.google.com/a/users/answer/9896256) |
| 154 | Google Meet | Raise or lower hand | `Ctrl+Alt+K` | wrong | Ctrl+Alt+H raises or lowers the hand. Ctrl+Alt+K increases participant tiles. | [Help](https://support.google.com/a/users/answer/9896256) |
| 155 | Google Drive | Focus search | `Slash` | correct |  | [Help](https://support.google.com/drive/answer/2563044) |
| 156 | Google Drive | Preview selected file | `Space` | wrong | Ctrl+Alt+P previews selected items. Space is listed for media playback in preview. | [Help](https://support.google.com/drive/answer/2563044) |
| 157 | Google Drive | Begin renaming | `F2` | correct |  | [Help](https://support.google.com/drive/answer/2563044) |
| 158 | Google Docs | Toggle bold | `Ctrl+B` | correct |  | [Help](https://support.google.com/docs/answer/179738) |
| 159 | Google Docs | Toggle italics | `Ctrl+I` | correct |  | [Help](https://support.google.com/docs/answer/179738) |
| 160 | Google Docs | Toggle underline | `Ctrl+U` | correct |  | [Help](https://support.google.com/docs/answer/179738) |
| 161 | Google Docs | Find text | `Ctrl+F` | correct |  | [Help](https://support.google.com/docs/answer/179738) |
| 162 | Google Docs | Start a comment | `Ctrl+Alt+M` | correct |  | [Help](https://support.google.com/docs/answer/179738) |
| 163 | Google Slides | Toggle bold | `Ctrl+B` | correct |  | [Help](https://support.google.com/docs/answer/1696717) |
| 164 | Google Slides | Toggle italics | `Ctrl+I` | correct |  | [Help](https://support.google.com/docs/answer/1696717) |
| 165 | Google Slides | Toggle underline | `Ctrl+U` | correct |  | [Help](https://support.google.com/docs/answer/1696717) |
| 166 | Google Slides | Insert a slide | `Ctrl+M` | correct |  | [Help](https://support.google.com/docs/answer/1696717) |
| 167 | Google Sheets | Find text | `Ctrl+F` | correct |  | [Help](https://support.google.com/docs/answer/181110) |
| 168 | Google Sheets | Open replacement options | `Ctrl+H` | correct |  | [Help](https://support.google.com/docs/answer/181110) |
| 169 | Google Sheets | Show shortcuts | `Ctrl+Slash` | correct |  | [Help](https://support.google.com/docs/answer/181110) |
| 170 | Google Calendar | Jump to today | `T` | correct | Enable Calendar shortcuts. | [Help](https://support.google.com/calendar/answer/37034) |
| 171 | Google Calendar | Switch to week view | `W` | correct | Enable Calendar shortcuts. | [Help](https://support.google.com/calendar/answer/37034) |
| 172 | Google Calendar | Switch to month view | `M` | correct | Enable Calendar shortcuts. | [Help](https://support.google.com/calendar/answer/37034) |
| 173 | Google Calendar | Focus search | `Slash` | correct | Enable Calendar shortcuts. | [Help](https://support.google.com/calendar/answer/37034) |
| 174 | Google Keep | Start a note | `C` | correct |  | [Help](https://support.google.com/keep/answer/12862970) |
| 175 | Google Keep | Focus note search | `Slash` | correct |  | [Help](https://support.google.com/keep/answer/12862970) |
| 176 | Google Keep | Move to next note | `J` | correct |  | [Help](https://support.google.com/keep/answer/12862970) |
| 177 | Google Photos | View the preceding picture | `Left` | not found | The supplied shortcuts URL returned 404. No maker-authored mapping located in Photos Help. | [Help](https://support.google.com/photos/) |
| 178 | Google Photos | View the following picture | `Right` | not found | The supplied shortcuts URL returned 404. No maker-authored mapping located in Photos Help. | [Help](https://support.google.com/photos/) |
| 179 | Google Photos | Toggle picture details | `I` | not found | The supplied shortcuts URL returned 404. No maker-authored mapping located in Photos Help. | [Help](https://support.google.com/photos/) |
| 180 | Google Forms | Add a question | `Ctrl+Shift+Enter` | correct |  | [Help](https://support.google.com/docs/answer/6026976) |
| 181 | Google Forms | Show shortcuts | `Ctrl+Slash` | correct |  | [Help](https://support.google.com/docs/answer/6026976) |
| 182 | Google Forms | Undo a change | `Ctrl+Z` | correct |  | [Help](https://support.google.com/docs/answer/6026976) |
| 183 | Outlook on the web | Open a reply | `Ctrl+R` | correct | Outlook shortcut scheme. | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-for-outlook-3cdeb221-7ae5-4c1d-8c1d-9e63216c1efd) |
| 184 | Outlook on the web | Open a group reply | `Ctrl+Shift+R` | correct | Outlook shortcut scheme. | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-for-outlook-3cdeb221-7ae5-4c1d-8c1d-9e63216c1efd) |
| 185 | Outlook on the web | Send this draft | `Ctrl+Enter` | correct | Outlook shortcut scheme. | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-for-outlook-3cdeb221-7ae5-4c1d-8c1d-9e63216c1efd) |
| 186 | Word for the web | Toggle bold | `Ctrl+B` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-word-95ef89dd-7142-4b50-afb2-f762f663ceb2) |
| 187 | Word for the web | Toggle italics | `Ctrl+I` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-word-95ef89dd-7142-4b50-afb2-f762f663ceb2) |
| 188 | Word for the web | Toggle underline | `Ctrl+U` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-word-95ef89dd-7142-4b50-afb2-f762f663ceb2) |
| 189 | Excel for the web | Toggle bold | `Ctrl+B` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-excel-1798d9d5-842a-42b8-9c99-9b7213f0040f) |
| 190 | Excel for the web | Toggle italics | `Ctrl+I` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-excel-1798d9d5-842a-42b8-9c99-9b7213f0040f) |
| 191 | Excel for the web | Toggle underline | `Ctrl+U` | correct |  | [Help](https://support.microsoft.com/en-us/office/keyboard-shortcuts-in-excel-1798d9d5-842a-42b8-9c99-9b7213f0040f) |
| 192 | Teams for the web | Toggle microphone | `Ctrl+Shift+M` | correct |  | [Help](https://support.microsoft.com/office/2e8e2a70-e8d8-4a19-949b-4c36dd5292d2) |
| 193 | Teams for the web | Toggle camera | `Ctrl+Shift+O` | wrong | No web shortcut. Use the meeting camera control after confirmation. Ctrl+Shift+O is listed for desktop only. | [Help](https://support.microsoft.com/office/2e8e2a70-e8d8-4a19-949b-4c36dd5292d2) |
| 194 | Teams for the web | Leave the call | `Ctrl+Shift+H` | correct |  | [Help](https://support.microsoft.com/office/2e8e2a70-e8d8-4a19-949b-4c36dd5292d2) |
| 195 | GitHub | Focus search | `Slash` | correct |  | [Help](https://docs.github.com/en/get-started/accessibility/keyboard-shortcuts) |
| 196 | GitHub | Find a repository file | `T` | correct |  | [Help](https://docs.github.com/en/get-started/accessibility/keyboard-shortcuts) |
| 197 | GitHub | Jump to a line | `L` | correct |  | [Help](https://docs.github.com/en/get-started/accessibility/keyboard-shortcuts) |
| 198 | GitHub | Submit a comment | `Ctrl+Enter` | correct | Ordinary comment field. Review comments have different bindings. | [Help](https://docs.github.com/en/get-started/accessibility/keyboard-shortcuts) |
| 199 | GitLab | Focus search | `Slash` | correct |  | [Help](https://docs.gitlab.com/user/shortcuts/) |
| 200 | GitLab | Show shortcuts | `Shift+Slash` | correct |  | [Help](https://docs.gitlab.com/user/shortcuts/) |
| 201 | GitLab | Submit a comment | `Ctrl+Enter` | correct | Ordinary comment field. A review can stage a pending comment instead. | [Help](https://docs.gitlab.com/user/shortcuts/) |
| 202 | Slack web | Send a message | `Ctrl+Enter` | correct | Requires the Enter preference for a new line. Always ask before sending. | [Help](https://slack.com/intl/en-gb/help/articles/115005523006-Set-your-Enter-key-preference-Set-your-Enter-key-preference) |
| 203 | Slack web | Insert a line break | `Shift+Enter` | correct |  | [Help](https://slack.com/help/articles/201374536-Slack-keyboard-shortcuts) |
| 204 | Slack web | Edit your previous message | `Up` | correct | Default preference in the message field. | [Help](https://slack.com/help/articles/201374536-Slack-keyboard-shortcuts) |
| 205 | Discord web | Jump to a conversation | `Ctrl+K` | not found | Windows hotkeys do not establish browser behavior. | [Help](https://support.discord.com/hc/en-us/articles/225977308) |
| 206 | Discord web | Search messages | `Ctrl+F` | correct |  | [Help](https://support.discord.com/hc/en-us/articles/115000468588-How-to-Use-Search-on-Discord) |
| 207 | Discord web | Move to the next channel | `Alt+Down` | not found | Windows hotkeys do not establish browser behavior. | [Help](https://support.discord.com/hc/en-us/articles/225977308) |
| 208 | Notion | Toggle bold | `Ctrl+B` | correct |  | [Help](https://www.notion.com/help/keyboard-shortcuts) |
| 209 | Notion | Toggle italics | `Ctrl+I` | correct |  | [Help](https://www.notion.com/help/keyboard-shortcuts) |
| 210 | Notion | Toggle underline | `Ctrl+U` | correct |  | [Help](https://www.notion.com/help/keyboard-shortcuts) |
| 211 | Trello | Focus search | `Slash` | correct |  | [Help](https://support.atlassian.com/trello/docs/filtering-vs-searching/) |
| 212 | Trello | Open filters | `F` | correct |  | [Help](https://support.atlassian.com/trello/docs/filtering-vs-searching/) |
| 213 | Trello | Toggle cards assigned to you | `Q` | not found | Q filters for assigned cards. Clearing is documented as X. Repeating Q to toggle was not established. | [Help](https://support.atlassian.com/trello/docs/filtering-vs-searching/) |
| 214 | Jira | Focus search | `Slash` | correct |  | [Help](https://support.atlassian.com/jira-software-cloud/docs/navigate-to-your-work/) |
| 215 | Jira | Open creation form | `C` | correct |  | [Help](https://support.atlassian.com/jira-software-cloud/docs/use-keyboard-shortcuts/) |
| 216 | Jira | Show shortcuts | `Shift+Slash` | correct |  | [Help](https://support.atlassian.com/jira-software-cloud/docs/use-keyboard-shortcuts/) |
| 217 | Confluence | Toggle bold | `Ctrl+B` | correct |  | [Help](https://support.atlassian.com/confluence-cloud/docs/keyboard-shortcuts-markdown-and-autocomplete) |
| 218 | Confluence | Toggle italics | `Ctrl+I` | correct |  | [Help](https://support.atlassian.com/confluence-cloud/docs/keyboard-shortcuts-markdown-and-autocomplete) |
| 219 | Confluence | Toggle underline | `Ctrl+U` | correct |  | [Help](https://support.atlassian.com/confluence-cloud/docs/keyboard-shortcuts-markdown-and-autocomplete) |
| 220 | Netflix | Toggle playback | `Space` | correct |  | [Help](https://help.netflix.com/en/node/24855) |
| 221 | Netflix | Enter full screen | `F` | correct |  | [Help](https://help.netflix.com/en/node/24855) |
| 222 | Netflix | Exit full screen | `Esc` | correct |  | [Help](https://help.netflix.com/en/node/24855) |
| 223 | Netflix | Toggle sound | `M` | correct |  | [Help](https://help.netflix.com/en/node/24855) |
| 224 | Twitch | Toggle playback | `Space` | not found | The proposed shortcut article returned 404. Player controls are described without this key. | [Help](https://help.twitch.tv/s/article/a-tour-of-your-channel-page?language=en_US) |
| 225 | Twitch | Toggle full screen | `F` | not found | The proposed shortcut article returned 404. Player controls are described without this key. | [Help](https://help.twitch.tv/s/article/a-tour-of-your-channel-page?language=en_US) |
| 226 | Twitch | Toggle sound | `M` | not found | The proposed shortcut article returned 404. Player controls are described without this key. | [Help](https://help.twitch.tv/s/article/a-tour-of-your-channel-page?language=en_US) |
| 227 | DuckDuckGo | Highlight next result | `J` | correct |  | [Help](https://duckduckgo.com/duckduckgo-help-pages/features/keyboard-shortcuts/) |
| 228 | DuckDuckGo | Highlight previous result | `K` | correct |  | [Help](https://duckduckgo.com/duckduckgo-help-pages/features/keyboard-shortcuts/) |
| 229 | DuckDuckGo | Focus search | `Slash` | correct |  | [Help](https://duckduckgo.com/duckduckgo-help-pages/features/keyboard-shortcuts/) |
| 230 | Dropbox | Move to previous file | `Up` | correct |  | [Help](https://help.dropbox.com/organize/keyboard-shortcuts) |
| 231 | Dropbox | Move to next file | `Down` | correct |  | [Help](https://help.dropbox.com/organize/keyboard-shortcuts) |
| 232 | Dropbox | Open selected file | `Enter` | correct |  | [Help](https://help.dropbox.com/organize/keyboard-shortcuts) |
| 233 | Spotify web player | Toggle playback | `Space` | correct |  | [Help](https://support.spotify.com/us/article/Keyboard-shortcuts/) |
| 234 | Spotify web player | Toggle sound | `M` | correct |  | [Help](https://support.spotify.com/us/article/Keyboard-shortcuts/) |
| 235 | Spotify web player | Show queue | `Shift+Alt+Q` | correct |  | [Help](https://support.spotify.com/us/article/Keyboard-shortcuts/) |
| 236 | Figma | Show shortcuts | `Ctrl+Shift+Slash` | correct | US keyboard question mark key. | [Help](https://help.figma.com/hc/en-us/articles/360040328653-Use-Figma-products-with-a-keyboard) |
| 237 | PowerPoint for the web | Advance one animation or slide | `Right` | correct |  | [Help](https://support.microsoft.com/en-us/topic/use-keyboard-shortcuts-to-deliver-powerpoint-presentations-1524ffce-bd2a-45f4-9a7f-f18b992b93a0) |
| 238 | PowerPoint for the web | Step back one animation or slide | `Left` | correct |  | [Help](https://support.microsoft.com/en-us/topic/use-keyboard-shortcuts-to-deliver-powerpoint-presentations-1524ffce-bd2a-45f4-9a7f-f18b992b93a0) |
| 239 | PowerPoint for the web | End the presentation | `Esc` | correct |  | [Help](https://support.microsoft.com/en-us/topic/use-keyboard-shortcuts-to-deliver-powerpoint-presentations-1524ffce-bd2a-45f4-9a7f-f18b992b93a0) |
