# Private windows

`PrivateWindow` is the one place that decides whether a browser window is private.
Anything that reads a window behind the one in use should ask `Desktop.PrivateCheck`.
On its own this adds the check only. Nothing in GODVIEW calls it yet.

The title is not enough. Chrome on Windows shows the same title for a page in
Incognito as for any other page. Only an empty “New Incognito Tab” says so, which
makes a quick try look fine.

| Browser | Sign of a private window | Proof of a normal window |
| --- | --- | --- |
| Chrome, Brave | Brackets after the browser's name on its own top element (`BrowserRootView`), in any language, or the profile button | That element was read, and has no such brackets |
| Edge | `[InPrivate]` in the title, or the signs above | As above |
| Firefox | Its taskbar group ends with `;PrivateBrowsingAUMID`, or its title ends with extra words | The title ends with the plain name, and Windows answered about the group |
| Any other browser | A known word at the end of the title | None. It is not read in the background |

Without proof the answer is “I can't tell”, and the window is not read. Guest windows
count as private.

`incognito.tsv` holds the window name and button of Chromium 158 in each language,
taken from its own language files.

## Checks

- `dotnet run --project tests/private-window`: 256 checks, with the names from every language

## Not checked

Nothing here was run on Windows. If a browser doesn't expose `BrowserRootView`, its
normal windows are refused too, so check both halves below. Firefox set to never
remember history may look like a normal window. The words in Brave, Edge and Firefox
in other languages were not looked up.

**On Windows, one step:** run `tests/PrivateWindow.ps1` with a normal and a private
window of each browser open on any website. It lists each window with the signs it
found, and changes nothing. Every private window must have a sign, and every normal
Chrome, Edge or Brave window must show `BrowserRootView`.
