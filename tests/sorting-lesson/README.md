# The lesson for sorting requests, off and on

`src/SortingLesson.cs` lets the 4B model use its own training for one question: is this a request or only talk, and which kind of action.
It is off. `ORBIT_SORTING_LESSON=1` switches it on for the next start. The file is `lesson-3-4B.gguf` in the folder of the models, or
wherever `ORBIT_SORTING_LESSON_FILE` says. It is not in git (66 MB, SHA-256 in the source).

- Only that question gets it. Every other request to the engine says "scale 0", because llama.cpp leaves a loaded lesson on wherever nothing is said.
- Off, missing, damaged, another model, or an engine that won't start with it: Godview works as without it, and sends the same bytes as before.
- When it calls a sentence talk that Godview's own rules call a request ("Open Paint, I meant Calculator"), today's way is asked too and decides.
- Follow-ups ("play that again"), other languages and unfinished sentences always go today's way.
- Every rule and every question before a risky step comes after it, unchanged.

`pwsh Compare.ps1` runs the whole app on an imitation PC with the real model, once without and once with the lesson. It makes no sound and
touches no window, key or mouse. One piece per start. The top of the script explains it.

`dotnet run -- files <app folder> <desktop assemblies or -> <lesson file>` checks a good, a damaged and a missing file.
`dotnet run -- start ...` lets the built app start its own engine without the lesson, with a damaged file and with the lesson (Windows, Godview closed).
