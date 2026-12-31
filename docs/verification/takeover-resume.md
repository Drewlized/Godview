# Continue after a takeover

Moving the mouse, typing or changing windows still ends the task at once and
clears queued requests. The stop message now also says that “continue” picks
the task up. Nothing restarts until the person says or types it.

- Only a task made of on-screen steps can continue, only as the next request,
  and only within five minutes. It is kept in memory and never saved.
- The original window must still exist and be in front. Otherwise GODVIEW names
  it and waits.
- It inspects the window again and asks for step approval again. A text field
  must be selected again before typing.
- A click, typed text or Enter that finished before the takeover is never
  repeated. Scrolling, switching windows, opening a tab and selecting a field
  can be repeated.
- If input was being sent when the person took over, the result is uncertain.
  GODVIEW names that step and does not offer to continue.
- Finished steps still count toward the eight-step limit.
- Requests with private details, form drafts and “click this” requests are not
  kept. Stop, a retraction or any other request drops the task.

## Checks

On Linux with .NET SDK 10.0.116:

- `dotnet run --project tests/takeover-resume -c Release` passed 84 checks. They
  compile the real decision and turn code against a stand-in for Windows.
- `dotnet run --project tests/speech-completion -c Release` passed.
- `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true`
  had no warnings or errors.

Not run: `tests/Offline.ps1`, `tests/TakeoverTrial.ps1` and the application.
The connection to `Popup.Run` and `Operate`, and dropping the task on stop or a
retraction, were only compiled and read. On Windows, repeat the takeover trial,
then move the mouse during a two-step task, say “continue” and confirm that the
first step does not happen again. P0-14 remains open.
