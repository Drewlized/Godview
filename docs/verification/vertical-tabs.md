# Vertical tabs and spoken text endings

No browser was opened for this work. Everything below was checked with imitation windows on a
private desktop, stand-in actions and pure rules.

## Vertical tabs

Switching by number or direction accepts one row above the page or one column beside it. In a column
the order is from the top. "Next", "below" and "down one tab" go down; "previous", "above" and "up a tab"
go up. "Left tab" and "right tab" in a column, and "tab below" on a row, ask which one was meant.

A column is used only when all of these hold:

- one selected tab, and one list that holds every tab, beside the page and not inside it;
- the browser reports a position and a total for every tab, the total equals the number of visible
  tabs, and the positions run in order from the top;
- the list cannot be scrolled.

Otherwise the request is refused with a reason. The list is read again before selecting, as for a row.

| `tests/vertical-tabs/VerticalTabs.ps1` | Pass | Fail |
| --- | --- | --- |
| before | 24 | 42 |
| after | 67 | 0 |

### What browsers expose

Read from public source, not tried in a running browser.

| Browser | Found | Not confirmed |
| --- | --- | --- |
| Chrome (Chromium) | Tab list and tab roles, selection, position and total; pinned and other tabs scroll separately; expanded pinned tabs share rows | Whether the total counts tabs in collapsed groups |
| Brave | Tabs scrolled out of view are made invisible; positions are updated | Whether the total still counts the invisible tabs |
| Firefox | Vertical list with a separate pinned area, a grid when expanded; position, total and off-screen state reach UI Automation | Live values |
| Edge | Closed source; Microsoft's pages describe only the feature | Everything about how the tabs are exposed |
| Vivaldi | Nothing conclusive in public source | Everything about how the tabs are exposed |

Pinned tabs that share a row do not form a column, so such a list is refused. A browser that gives no
positions or totals is refused too.

## Spoken text endings

These rules (`src/SpokenDictation.cs`) apply to speech only. Typed requests keep every word.

- "Type hello full stop" types `hello.`. "Type the train came to a full stop" keeps its words.
- "Type quote never mind unquote" types `never mind`, also with "end quote".
- "Type the words I mean it" types `I mean it`. "The words" is left out only before quotation marks or a
  pause, before a single word after "the word", or before a short clause such as "I mean it".
  "Type the words matter to me" and "Type the words no thanks" keep every word.
- A single dictated word loses the full stop that the recognizer added. Longer text keeps it.

A request that also names a place or another step is not changed.

| Phrases, wrong action / passed | Before | After |
| --- | --- | --- |
| `phrases.tsv` (102) | 3 / 90 | 0 / 93 |
| `guards.tsv` (37) | 0 / 37 | 0 / 37 |
| `endings.tsv` rows 1-60 | 23 / 34 | 0 / 60 |

`endings.tsv` was written in three steps, and the first run of each unseen part is the fair score:

| Unseen phrases | First run | Then |
| --- | --- | --- |
| every third row of 1-60 | 20 of 20 | |
| rows 61-84 | 18 of 24, five wrong | "The words" was removed from ordinary sentences. The rule was narrowed, and rows 11-13 now expect the words to stay |
| rows 85-105 | 19 of 21, two differences | A quotation ending in a question mark was missed and is fixed. Row 104 had a wrong expectation: the app searches the page |

After those changes none of the 105 phrases is unseen. Recognizers may write these words differently, and
no real speech was used.
