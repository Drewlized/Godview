# Skydive behavior checks

`behaviors.tsv` lists 38 behaviors and reported faults from the Skydive research,
and where GODVIEW is checked for each one. `Program.cs` checks the 14 that depend on
the app's own rules. It loads the built app, opens no window and sends no input.

On Windows:

```
dotnet build src/DrewOrbit.csproj -c Release
dotnet run --project tests/skydive-behaviors -c Release -- <folder with DrewOrbit.dll>
```

- `FAIL` is a wrong rule. The exit code is 1.
- `GAP` is a known missing ability. It does not fail the run.
- `NOW` means a gap looks closed. Confirm it, then turn the line into a check.
- A renamed rule stops the run, so it can never count as a pass.

Lines marked `windows` say what to try by hand. These are rule checks, not
integrated trials. Do not count them in the Skydive scorecard. Screens, pointing
accuracy and everyday tasks belong to the separate practice set.

## Result at c2d0f37

Run on Linux with stand-ins for the WPF libraries: 212 passed, 27 failed, 4 gaps.
It has not been run on Windows.

- 24 failures: delete, send and buy controls labeled in Spanish, French, German,
  Portuguese, Italian, Japanese, Korean, Chinese, Russian, Hindi or Kannada can be
  pressed without review. This needs the person to name a link, list item or tab,
  or to point at any control. Only a few Spanish words are recognized today.
- 3 failures: “Book now” by name or pointing on a link, list item or tab, and
  “Deploy to production” and “Merge pull request” the same way or by pointing at
  a button.
- Gaps: the eight-step limit, drag, double-click and right-click.
