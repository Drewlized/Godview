# Reading controls in bulk, and the two-second wait

Base: main at 3b6ded4. Windows 11, Chrome 159.0.8154.113. Every window was a synthetic one on a private desktop. Chrome used a throwaway profile and a local file page. The PC was shared with other work during all runs, so compare the columns, not the absolute times.

## Where controls are read

Counts come from reading the code. “Item” is one control in the window.

| Reader | Calls to the other app before | Now |
| --- | --- | --- |
| Planner list and named click, any window | 1 per item and 1 per parent | Chromium windows: 1 per parent. Others: unchanged |
| The same, browser page | 1 search for all documents, 1 filtered search | 1 search that ends at the first visible document, 1 filtered search |
| Browser page addresses in that list | 2 for each of up to 12 links | Unchanged |
| Number board, card labels, spoken context | The same reader as above | As above |
| Selected tab, asked again by most browser guards | 1 search and about 3 per tab | 1 search that brings the values with it |
| Printed text on a video card | 1 search and up to 4 per text | 1 search that brings the values with it |
| Numbered tabs, tab work | 1 search with values | Unchanged |
| Next tab by focus | 1 search and several per tab | Unchanged |
| Freshness check before a click | About 6 to 8 | Unchanged, live |
| Exposure check before a click | About 4 for the point, then about 3 for each level under it | Unchanged, live |
| Duplicate and caption checks | 1 search, then 4 to 5 for each reference | Unchanged, live |
| Dialog notice | Up to 4 points, up to 16 parents each | Unchanged |

Cached values only find a control. The check just before a click still reads the live control.

## Three ways to read a window

Each round read every way once, in rotating order. “Level” is one request per parent. “Subtree” is one request for everything. “Same” means equal name, role, box, enabled, offscreen, password and pattern values, in the same order as reading item by item.

| Window | Items | Calls: item by item, level, subtree | Level time | Subtree time | Same |
| --- | --- | --- | --- | --- | --- |
| Chrome | 1,048 | 1,137, 89, 1 | 0.07 | 0.05 | Both |
| WPF | 538 | 820, 282, 1 | 0.72 | 0.66 | Both |
| WPF, 5,000 virtual rows | 104 made | – | 0.76 | 0.63 | Both |
| WPF, 60 levels deep | – | | 0.95 | 0.67 | Both |
| WPF, slow provider | – | | 0.85 | 0.99 | Both |
| Win32 common controls | 426 | – | 0.93 | 0.69 | Both |
| WinForms | 167 | – | 0.99 | – | Level only. Subtree lost 101 controls |
| WinForms, 5,000 virtual rows | 1,200 cap | – | 2.04 slower | 3.77 slower | Level |

A dash means the number was not kept. Times are the middle ratio to reading item by item. Chrome over 23 rounds: item by item 2,367 ms median and 3,699 ms p95, level 186 and 239 ms, subtree 113 and 178 ms. These rounds ran on the earlier base 0d2d02e under heavy load. `FindAll` gave the same Chrome controls in a different order, and extra controls in WinForms and Win32. The WinForms list was measured once.

**Decision.** Chromium windows are read one parent at a time. Other windows are still read item by item: the gain is small, one request cannot be stopped halfway, long flat lists get slower, and the subtree request is wrong in WinForms. A failed request falls back to single steps. After one request over 400 ms, the rest of that read uses single steps. The time limit, Stop, one read at a time and partial results are unchanged.

## Before and after, in the product

Two runs of 25 reads for each version, taken in turn.

| Chrome | Before, median and p95 | After, median and p95 |
| --- | --- | --- |
| Planner list and named click, 54 items | 82 and 136 ms, 95 and 124 ms | 66 and 86 ms, 58 and 152 ms |
| Spoken context | 77 and 111 ms, 95 and 123 ms | 63 and 76 ms, 55 and 105 ms |
| Printed text on 12 links | 24 and 41 ms, 26 and 49 ms | 15 and 27 ms, 9 and 14 ms |
| Selected tab among 20 | 42 and 64 ms, 34 and 42 ms | 32 and 37 ms, 29 and 35 ms |

The written-out read has the same 144 lines before and after, apart from the memory figure Chrome puts in its tab name. The slowest tenth of planner reads did not clearly improve.

A whole Chrome window through the product's reader, as for an app built on Chromium: item by item 384 ms median and 601 ms p95, in bulk 63 and 81 ms with 89 requests, the same 1,048 controls in the same order. With 5,000 buttons in one list, capped at 1,200: 345 and 471 ms, then 195 and 240 ms, the same controls.

While the page kept changing, the bulk read never found fewer than 1,048 controls. Reading item by item once found 400.

## The two-second wait

It was ours to fix. UI Automation moves the keyboard focus to a control before it acts on it. When the window is not in front, the focus never arrives and each action waits two seconds. The app itself answered in under 35 ms. The newer Windows client can act without that step, so `QuietAction` uses it when the window is not in front. It must find a control with the same runtime ID, it looks before the last live check, and it sends the action once. If it finds nothing, the ordinary action is used. A window in front behaves as before.

A whole click, with every check, in a background window. One click for each.

| Control | Before | After |
| --- | --- | --- |
| WinForms tab, tree, list box, list view, check box, button, combo box, menu | 2,013 to 2,041 ms | 14 to 34 ms |
| Win32 tab, tree, list box, combo box | 2,023 to 2,042 ms | 17 to 49 ms |
| WPF tab, tree, list, check box, button, combo box | 2,016 to 2,042 ms | 12 to 47 ms |
| Radio button, WinForms and WPF | 2,011 to 2,019 ms | 2,023 to 2,025 ms, unchanged on purpose |
| Win32 radio button and check box | Failed | Failed the same way |

All but the last row took effect, before and after.

Classic radio buttons are chosen by the focus itself. The first version skipped that and the grounding trial `radio-named` failed. They now keep the ordinary action and its wait.

The first version also made a stopped window look like one with no controls, because the newer client waits only two seconds for a connection. `tests/StalledControls.ps1` caught it. The client now waits longer than the reader’s own five-second limit.

## On the second series

Moved onto the second series (657184a). One conflict, in the search for the visible page: it now ends at the first visible document and keeps the series' wait for a page that is still loading.

Run again on a hosted computer with Windows Server 2025 and no graphics card, clicking the way the app does, with its visible pointer.

| Whole click, one for each kind of control | Time |
|---|---|
| Window in front: tab, tree row, list row, option button, check box, button, list box and menu, in WPF and in WinForms | 24 to 72 ms, all took effect |
| Window behind: button, check box and tab | 21 to 88 ms |
| Window behind: option button | About 2,020 ms, on purpose, because the focus itself chooses it |
| Chrome 159, button, check box and link | 12 to 165 ms |

Rows, menus and list boxes bring their window to the front first. In a window that can't come to the front, on a private desktop, the action alone took 18 to 56 ms. A WinForms option button did not take effect there with the pointer. It did on the ordinary desktop, 4 of 4. The WPF menu and the plain Win32 option button and check box did not take effect there either, as on the PC.

When the fast way finds nothing to act on, the ordinary way runs and can still wait its two seconds.

**A changed control still stops the click.** The control is looked up before the last live check, so the test changes something in between: `-Scenes stop-wpf,stop-forms,chrome-stop`.

- WPF and WinForms, button and check box: the window moved, was hidden, was renamed or was blocked by a message box, or the control was renamed, moved, turned off or hidden. 32 of 32 stopped.
- A web page in Chrome, two buttons, a check box and a link: renamed, moved, turned off, hidden or covered, and another mail under the same title for Delete. All stopped once Chrome reported the change. Chrome's first answer about a place can be up to about 150 ms older than the page. In one run a link that had just been covered, and a check box that had just been renamed, were still clicked for that reason. GODVIEW had the same gap before.
- A page's title and, except for names such as Delete, its address may change without stopping the click. Pages do that all the time.

Not tested: a program that hangs at that moment, two steps in a slow program, a click followed by a key press in the front window, and tabs, lists and menus that change at the last moment.

## Checks

Run on the final code, one at a time.

- `dotnet build src/DrewOrbit.csproj -c Release --no-incremental`: 0 warnings, 0 errors.
- `tests/Grounding.ps1`: 100 trials, 96 right, 2 wrong, 1 miss, 1 refusal. The same as main.
- `tests/Obstruction.ps1`, `tests/TabStep.ps1` and `tests/StalledControls.ps1`: passed.
- `tests/Offline.ps1`: 439 passed.
- `tests/BulkControls.ps1`: controls that vanish during a read, a provider whose code throws and a provider that stops for five seconds all passed. The stopped one ended after 5.3 s.

Repeat with `pwsh -NoProfile -File tests/BulkControls.ps1 -Browser`. Name single windows with `-Scenes`, and compare another copy of the code with `-Source`.

## Not proven

- Edge, Electron and WebView2 apps. A whole Chrome window stood in for an app built on Chromium.
- Any window in front. The ordinary action is kept there and its time was not measured.
- The fallback after a failed bulk request. WPF hid the thrown error, so no scene made a request fail.
- Plain Win32 push buttons and list views were not clicked.
- A WPF menu. It opens only in an active window, so it did not open before or after.
- Real apps, real pages and a quiet PC.
- One Chromium parent with a very large flat list is one request that cannot be stopped halfway. With 5,000 buttons a whole read took 195 ms median for the first 1,200.
