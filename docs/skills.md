# App skills

A skill says how to do one real task in one app: how people ask for it, which controls or keys do it, how each step is checked, what can go wrong, and where that was read. Skills are data in `src/skills/`, one file per app. Skills that were seen working in the real program (`"tested": "github"` or `"pc"`) are on, for requests that are clear. `ORBIT_SKILLS=1` also uses the others, as described below, and `ORBIT_SKILLS=0` switches all of it off.

## What a skill can never do

- It has no field for a permission, a program, a command or a screen position. Unknown fields are an error, and that skill is left out.
- It can't skip a question. The app decides at every step, from the control's own label, exactly as it does without skills.
- It can only open a page that is on the list in `src/SkillApps.cs`. That list is code: settings pages, and pages of YouTube, Gmail, Google Docs and Steam that only show something. Words from the request become one encoded value.
- It can only act in an app or website from the same list. The website is checked by its address, not by its title.
- Keys that close, print, erase or leave the app are refused by the step format.

## How a request finds a skill

`SkillFinder` only reads words, without a model, the screen or the network.

1. An app that is named wins: "In Excel, freeze the top row".
2. Then the app in front, with the website before the browser.
3. Then the Windows settings, which can be asked for from anywhere: "my screen is too yellow".

The whole request has to fit one phrase. One more word such as "and then" or "Google for" means another request, and the skill stays out. The same words in another order only lead to a question. "How do I ..." is explained and nothing is touched.

A request in unusual words may find nothing. Then up to two skills that are about the same words go to the planner as a hint, marked as something to ignore when it is another task. The planner looks at the screen and asks what it asks today.

## When no phrase fits

`SkillPick` asks GODVIEW's own local model, right before the planner would start. So conversation never waits for it.

1. The model gets the titles of the app in front and answers with a number, or 0 for none of them. When no app that has skills is in front, the list is the Windows settings.
2. It reads the picked title alone and says yes or no. This second reading is there to avoid needless questions.
3. After two times yes, one short question follows: "Keep the top row in view in Excel?" The steps run only after the person's yes.

Everything else goes to the planner as before, with the picked skill as a hint: no pick, a doubt, a skill that needs words from the person, or an answer that takes longer than 4 seconds for both readings. A plain "no" also goes there, with the note that this task was not meant. "Not now", "skip it" and "no thanks" end it.

It works only with `ORBIT_SKILLS=1`, with the local engine, and with the 8B model or a larger one. The Balanced profile uses 4B for short requests, so it picks nothing there. A stale answer is refused in three places: `SkillPick.Pick` (the person said something else, or another window or page came to the front), the open question itself (any other request drops it, and it ends after 45 seconds), and again after the yes, before the first step.

## A skill

```json
{
  "id": "excel.freeze-top-row",
  "do": "Keep the top row in view",
  "say": ["(freeze|lock|pin) [the] (top|first|header) row"],
  "steps": [
    {"do": "press", "name": ["View"], "role": "TabItem"},
    {"do": "press", "name": ["Freeze Panes"], "role": "MenuItem"},
    {"do": "press", "name": ["Freeze Top Row"], "role": "MenuItem", "then": {"unsure": true}}
  ],
  "how": "On the View tab, choose Freeze Panes, then Freeze Top Row.",
  "source": "freeze", "checked": "page", "undo": "Freeze Panes, then Unfreeze Panes."
}
```

- `say`: `[may be left out]`, `(one|of|these)`, `{slot}`. `+on(captions)` stands for every ordinary way to say "turn on captions". There are also `+off`, `+show`, `+hide`, `+open`, `+make`, `+start`, `+stop` and `+change`. A leading `!` allows a single word.
- `steps`: see `src/KnownStep.cs`. Controls go by name and role. Steps may be empty when `go` opens the page that does it.
- `go`: a page to open first. `needs`: what has to be there. `wrong`, `undo` and `asks` are information for the person.
- `checked`: `page` when the maker's page names these keys or controls, `part` when it confirms the feature and a name or address comes from elsewhere, `other` when only someone else's page could be read.
- The role of a control and the names in `see` are rarely on a help page. They come from general knowledge of the app, whatever `checked` says. A wrong one stops the step or sends it to the planner. It never presses something else.
- `tested`: `none`, `github` or `pc`. It says where the steps really ran. Leave it out until they did. Steps that never ran are not carried out by themselves: the planner does them, looks before each one, and gets the steps as a hint. A skill that leaves every step to the person needs no proof.

A microphone or camera goes by the name of its button and never by its shortcut, because the shortcut would switch a muted microphone on.

## Skills that are written but switched off

`"off": true` keeps a skill out of the library: no phrase finds it, the model isn't shown it and the planner gets no hint from it. `ORBIT_SKILLS=1` brings all of them back, for a trial. A program that only has such skills carries `Waits:true` in `src/SkillApps.cs`, so without that switch GODVIEW treats it like any program it doesn't know.

The creative programs came in this way: Photoshop, Premiere, After Effects, Illustrator, Blender, GIMP, Krita, DaVinci Resolve, Audacity, Paint, Clipchamp, Canva and Photopea. After a skill has worked in the real program, take `off` away and add `tested`. `tests/skills` refuses a skill that has both, and a `Waits` that is no longer true.

No skill that is off may press Enter or Delete, or start a recording or a render. Export and "save as" only open the program's own window. The last press there is the person's.

## Checking

`dotnet run -c Release --project tests/skills -- .` needs no Windows and about 20 seconds.

`requests.tsv` holds 378 requests in ordinary words. Two sets of 50 in it were first run before any phrase was changed for them: 30 and 29 found the right skill and none found a wrong one. Of the 21 that the second set missed, 16 had the right skill among the two hints. These are the honest numbers for new wording. The 378 of 378 after that only guards what works.

`dotnet run -c Release --project tests/skill-pick -- .` checks `SkillPick` with a stand-in for the model. `-- --model URL FILE` runs a set of requests through the same code with a real llama-server.

Measured on 2026-12-30 with Qwen3-VL-8B Q4_K_M, phrases included, each request once:

| Set | Right skill | Nothing | Wrong question | Question for a request marked "no skill" |
|---|---|---|---|---|
| 89 + 47 requests, used while building | 77 | 8 | 4 | 12 |
| 89 + 37 requests, run once at the end | 72 | 13 | 4 | 4 |

The marks are older than some skills. Several of the requests in the last column have a fitting skill now, such as "I need a contents page". The first set ran in two parts, because the server ran out of memory in between.

On a busy processor a request took 2 to 7 seconds in the middle, and over a minute when the list of another app had to be read first. The time on a graphics card has not been measured. If both readings take longer than 4 seconds there, no question comes.
