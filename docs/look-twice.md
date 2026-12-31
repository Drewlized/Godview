# Look twice in an app it doesn't know

Off by default. `ORBIT_LOOK_TWICE=1` turns it on.

## What is checked today, in every app

- The rules judge the control's own label (`Desktop.Automatic`, `OrdinaryClick`, `LastingEffect`, `UnclearCommand`). A label that is unclear or could have a lasting effect gets a question. So does a bare point without a control. `SecondCheck` then compares the press with the person's own words.
- `Desktop.Execute` asks the chosen control again, right at the press: same name, kind and place, enabled, visible, not covered, same window. A small move of the same control is followed. Otherwise the task ends with an error.

Not checked: whether a second control with the same name appeared while the model was thinking. `Automatic` counts names in the old reading. And a change ends the task, although a new plan would often work.

## What this adds

Only for a click, double-click or right-click on a control that the model chose, in an unfamiliar place, right after the plan and before the rules above:

1. Ask the app again for the controls with this name and kind.
2. The same one is there and no new one has its name: go on.
3. It moved, vanished, was renamed or got a double: plan again from a new reading, once per step.
4. It differs again: press nothing and say so.

There is no new question. The existing ones already cover an unclear label that could lose or send something.

## Familiar

Apps and sites in `SkillApps`, and programs in the list of `SecondCheck`. In a browser the website counts, not the browser. A page whose address can't be read is unfamiliar. The addresses in `Intent.Sites` don't count: being able to open a site is not knowing its buttons.

Nothing is stored about which apps went well. It would save less than half a second per press and would keep a record of the programs someone uses.

## Time

The second reading gets at most 400 ms. A stuck call into another app can't be cut short, so it is left behind, and no other starts until it ends. Without an answer in time the press goes on to today's checks, which don't know about a new double. A new plan costs as much as any other plan, at most once per step.

## Limits

- Drags, typing and keys are not looked at twice.
- A double that the first reading missed, for example past its limit of 1,200 controls, looks new both times. The step then stops and suggests "show numbers".
- Tests use stand-in readings: `dotnet run -c Release --project tests/look-twice`. How long real apps take to answer, and how often they differ, needs a run on Windows. The turn log has a line `looked twice` with the result and the time.
