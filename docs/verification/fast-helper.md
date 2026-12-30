# Fast helper that watches and reacts

Base: main `3b6ded4` with the stack that ends in `scene-index.patch`, 2026-12-30. Built on Linux
with .NET SDK 10.0.116. **It has not run on Windows, and no real model has been
used.** It is off by default.

A slower planner decides what to do and hands over a short plan of up to five
steps. Each step is one named control and what should appear or go away after
it. The fast loop watches that window, presses each control when it is there,
checks the result and moves on. The planner is asked again only when the plan is
done or something is different from expected.

## What is connected now

| Part | State |
|---|---|
| `FastWatch`: Windows' change signals around one step in `Popup.Operate` | Connected behind `ORBIT_FAST_HELPER=1` |
| `SceneShadow`: changed parts of the screen | Connected when `ORBIT_SCENE_SHADOW=1` is also set |
| `FastLoop`, `FastTask`: plan, watch, press, check | Built and tested with stand-ins. **Nothing in the app calls them** |
| `FastDesk`: reads, checks and presses in a real window | Built. `Popup.FastDeskFor` prepares it. **Nothing calls that yet** |
| `IFastModel`, `IFastPlanner` | Only stand-ins exist, in the tests |

With the switch on, only the pause after a step changes. Today it is 240 ms.
It is never shorter. It grows while the window keeps changing, until 120 ms of
stillness or 1.2 seconds in total. The switch gives the helper no way to press
anything.

```powershell
[Environment]::SetEnvironmentVariable('ORBIT_FAST_HELPER','1','User')
```

Restart Godview. Set the value to `$null` to turn it off.

## Rules in the loop

- **Asked for.** The request must be nothing but presses, such as "open Library,
  then click Recent". Every word needs a known place in it. A question, a report
  ("he said click Recent"), "stop clicking", "tomorrow", a condition or another
  language goes back to today's path. The plan must press the same names in the
  same order, with none added or skipped. All of it is judged before the first
  step. This reads English only, so other languages always go back.
- **Never approves.** Labels such as OK, Allow, Continue, Install, Save and Send
  go back even when the person named them, and so does everything that
  `LastingEffect` lists. The app's `Automatic` rule is asked again before each
  press.
- **The small model can't press.** Its only answers are wait, ordinary and
  strange. It never sees or picks a target. A late, failed or missing answer
  gives no permission. An answer about a screen that changed is thrown away.
- **The place comes from the screen index.** There must be exactly one match, in
  a part that has been read, standing still for 120 ms. It is looked up again
  right before the press.
- **One press per step.** A press without a visible result is reported and not
  repeated, also when a later plan asks for it. Every such press is remembered.
- **What was there before proves nothing.** If the expected words were already on
  the screen before the press, or the words that should go away were not, the
  step can only count as changed. A button that does nothing is then reported.
- **The person first.** Before every look it honours a pause or a possible
  "stop", then the person's own mouse and keyboard, then the window in front.
- **Idle means nothing.** Signals are listened to only while a plan runs. There
  is no hook, thread, timer or look outside it.
- **Limits.** Five steps in a plan, four plans in a request, 30 seconds in a
  step, three questions to the model in a plan, 25 looks a second.

"Confirmed" is reported only if every step showed what the plan expected. A step
with no expectation counts as changed, not confirmed.

## The Windows side

`FastDesk` works on one window. **It takes no picture and needs no graphics
card.** For each look it asks Windows once for the names and places of the
visible controls and text, so it does not depend on the screen index trial. A
look that takes over 1.5 seconds counts as unread, and nothing is pressed.

Before a press all of these have to agree:

1. The loop's own reading finds exactly one control with the name.
2. `DirectClick`, today's search, finds a control in the same place.
3. `Automatic`, today's rule, says that no question is needed. For plain buttons
   that is a fixed list, such as Library, Settings, Next or Search. Other buttons
   are handed back, so they still get today's question.
4. `Desktop.Execute` makes its usual checks. Then, right before input: the
   person's input, the window in front, and `RequireReadyToDispatch`.

If it is certain that nothing was sent, the loop may look again. If input may
have been sent and the app does not say, the task ends with an error.

Still to do before it can be used:

- A planner that writes these short plans, and the small model.
- A call from the request path, away from the window's own thread, with a token
  that a stop, a correction or a new request cancels. `idle` is the `Activity`
  that `Operate` measured before planning.
- Pausing with the mouse counts as the person's input and ends the task, as in
  `Operate` today.

## Test on Windows

```powershell
pwsh -NoProfile -File tests/FastHelper.ps1
```

It opens its own small windows on a private desktop. Nothing appears on the
screen, and the mouse and keyboard stay free. To stop it early, run the same
command with `-Stop` in a second PowerShell window. It uses no AI model, screen
picture, network, microphone or saved setting. The last line must be
`PASS fast helper`. The lines that start with `TIME` hold the real speed and the
number of signals. Please keep them.

## Checked

- `dotnet run --project tests/fast-helper -c Release`: 129 checks passed. The
  loop runs on the real screen index with a stand-in window, clock, model and
  planner.
- "Stop" and mouse or keyboard use were each tried at 76 moments of a
  three-step task. Nothing was pressed afterwards.
- With a model that answers at random, 400 runs had no wrong or second press.
- Twenty-four safety and idle rules were removed one at a time. The tests failed
  each time.
- `tests/scene-index` passes 85 checks. The Release application and the Windows
  test compile with no warnings.

## Not proven

- Everything on Windows. `tests/FastHelper.ps1` has not been run yet.
- Other apps. That test only shows how plain Windows windows behave. Chrome and
  apps that draw everything themselves may send few signals, and a large page
  can take longer to read than the 1.5 seconds allowed.
- Real speed. In the test three steps took 1.8 seconds, of which the stand-in
  app took 1.3. Real reads and a real model add to that.
- Whether the small model can tell an ordinary window from a strange one.
- A window that moves during a plan. Changes at its new place can be ignored
  until the next regular look, at most 0.6 seconds later.
- With both switches on, a playing video can make each step's pause 1.2 seconds.
