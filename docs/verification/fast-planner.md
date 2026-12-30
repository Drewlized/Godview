# From one request to a short plan

Base: `fast-helper` and `second-check` on the combined series `16e18f7`, 2026-12-30. Built and tried
on Linux. **It has not run on Windows. Nothing in the app calls it.**

`FastPlanner` gives the fast helper its short plan. It only takes requests that
are nothing but presses in the window in front, such as "click Library, then
Albums, then Recent". Everything else goes back at once to today's path.

## Who decides what

1. **The person's words decide** what is pressed, how often and in which order.
   `FastAsked.Read` splits the request, and every word needs a known place in it.
2. **The screen decides what exists.** An exact name is taken. So is a name that
   differs only in an ending, a small word or one letter: "picture" for
   "Pictures", "inbox" for "Inbox (3)". No model is needed for these.
3. **The model is asked only about a longer name**, such as "Recent songs" for
   "recent", when exactly one control fits. It can agree or refuse. It can't
   choose another control, add a step or approve anything.
4. Two that fit, a link that only shares a word, or an answer in any other form
   ends the fast path. Today's path then takes the request.

A name that is not on the screen yet stays in the plan as the person said it.
The fast loop waits for it. If it never comes, the screen is read once more.

## The answer format

One entry for each doubtful name, in order: a control's number, `"later"` or
`"none"`. For "open recent and then paper": `[6,9]`.

```
root ::= "[" first "," next "]"
first ::= control | "\"none\""
next ::= control | "\"later\"" | "\"none\""
control ::= "1" | "2" | "3"
```

The grammar is made for each request, with only the numbers that are on the
list. At most 80 controls are sent. No text from the screen or the person gets
into the grammar. The answer is checked again afterwards, because another engine
could ignore it.

It is sent in the `grammar` field of `/v1/chat/completions`. This was read in the
llama.cpp source at `b13805` and tried with that server. Leave out
`response_format`: with it, the server uses the JSON rule in place of the
grammar. `Brain.FastPick` does this for the local engine only.

## The check before a plan starts

`FastPlanning.Check` judges the whole plan, whoever wrote it:

- `FastScope.Judge`: the same presses in the same order as the request, and no
  label that only a person may press, such as OK, Allow, Send or Delete.
- The screen: exact names first, and a longer name only when it is the only one.
- `SecondCheck.Examine` for every step.

None of them can approve. `Automatic` and every other check are still asked again
right before each press, so today's questions stay.

## The real models

Tried on a Linux server with Q4_K_M files from Qwen's own page and `llama-server`
`b13805`, without a graphics card. Of 129 requests, 34 were planned without a
model, 55 went back at once and 40 needed a model:

| | 4B | 8B |
|---|---|---|
| Right | 22 | 25 |
| Too careful, goes to today's path | 4 | 15 |
| **Would press the wrong thing** | **14** | **0** |
| Answers outside the format | 0 | 0 |

**4B says yes to every name that shares a word**, such as "Weather delays trains"
for "weather". `FastPick` therefore refuses 2B and 4B. The Balanced profile uses
4B, so there these requests take today's path.

Half of the traps were known when the instructions were reworded. The 14 requests
called `fresh` were written before the new wording was tried. 8B made no wrong
plan in those either. This is a small set, so 0 is not a promise.

The times on that server, 1.6 and 2.9 seconds in the middle, say nothing about
the PC.

## Tests

```powershell
dotnet run --project tests/fast-planner
```

Runs everything with stand-ins, in seconds. It opens nothing and uses no model.
With `-- --validator PATH` it also uses llama.cpp's own `test-gbnf-validator`.

With a real model, in a separate `llama-server`:

```powershell
llama-server -m MODEL.gguf --host 127.0.0.1 --port 8080 -c 4096 -np 1 --reasoning off -ngl 99
dotnet run --project tests/fast-planner -- --model http://127.0.0.1:8080
```

This only asks questions. It reads no screen and presses nothing. Stop it with
Ctrl+C in both windows. The last line counts right, careful and wrong plans.

`cases.jsonl` holds the requests. Add new ones instead of changing old ones to
suit a result.

## Checked

- 199 checks, with `test-gbnf-validator`: 290 wrong control numbers and 1,617 bad
  plans were all refused, and 562 answers fitted or failed the grammar as meant.
- 22 rules were removed one at a time. The tests noticed 21. The other one,
  the order in `FastScope.Judge`, is covered by a second rule in `Check`.
- The Release app builds with no warnings.

## Still to do

- A call from the request path, after the phrases that Godview already knows.
- `FastDesk.Screen`, which lists the controls, has only been compiled.
- English only. Other languages take today's path.
- The question uses the planner's slot in the engine, so the next ordinary plan
  may start a little slower.
- A planned step counts as changed, not as confirmed.
