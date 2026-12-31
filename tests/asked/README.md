# Is this a request, or is someone just telling something?

`src/Asked.cs` answers this once for the whole program. Every part that acts on words calls `Asked.Of(text)`:

| Answer | What the caller does |
|---|---|
| `Order` | goes on. No other rule about talk is needed |
| `Open` | decides with its own words ("month view", "louder", "file menu, export") |
| `Question` | may look it up or answer it, but changes nothing. A caller that sees the window may still open the part that answers it |
| `Passed` | the words are for somebody, for a box or for later. What they hold is not carried out |
| `Told` | does nothing |

What can't be taken back (delete, send, buy, answer, leave a call, shut down) is an `Order` only when it is asked plainly. "Is it okay to delete this file" and "did you finish the report? Send it to Dave" are not.

A report about a computer problem ("my laptop is crawling") is `Told`. `WindowsPlan` reads those itself and doesn't ask here.

`cases.txt` is the one list for all of them. Add a sentence there instead of a new rule about talk in your own file. "talk" must never come out as an order, "ask" must never come out as told, question or passed, and "know" never as told or passed. All are counted, because each side is easy to win alone. `~` marks a known miss.

    dotnet run -c Release
    dotnet run -c Release -- another-list.txt

New rules look good on the list they were made with. Write new sentences of both kinds first, and measure once.
