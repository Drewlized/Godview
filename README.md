# Godview for Windows

[Start here](START-HERE.md) · [Shared goal and release rules](docs/GOAL.md) · [Open work and acceptance tests](docs/BACKLOG.md)

Godview is a Windows 11 voice and text assistant with local inference, a floating overlay, UI Automation and on-device speech recognition. The app still uses the DrewOrbit assembly and the Drew Orbit data folder so existing settings remain compatible.

## Build

On Windows x64 use a .NET SDK with Windows desktop targeting support for .NET 10 and access to NuGet on the first restore. Run from the repository root in PowerShell.

~~~powershell
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o artifacts/program
pwsh -NoProfile -File tests/Offline.ps1
~~~

The build produces `artifacts/program/DrewOrbit.exe`. The offline checks build a disposable copy, redirect local settings and run the first section of Verify.cs on a private Windows desktop. They stop before tests that need model files. A passing check does not establish live speech, browsing, or takeover behavior.

## Runtime

This repository is a development checkout. The Windows Desktop Runtime 10, the local llama.cpp runtime under `engine`, its GGUF models and matching projectors, and the separate `voice` model directory are needed for full operation. See `src/strong-models.txt` for pinned hashes and model sources. Keep models and runtime assets out of Git. Check the licenses of each external package before redistribution. The two ONNX files required by the project are generic model assets with licenses alongside them.

To try a complete build on a development PC with the separate runtime assets, put copies of the approved runtime folders beside the executable, then run `artifacts/program/DrewOrbit.exe --tray`. That runs with listening off. Use a separate Windows test account or disposable VM for interactive checks. The standard app uses the same single-instance ID and per-user settings as other Godview builds.

## Working together

Each teammate clones the same private repository and opens their own clone in the desktop app. Give each independent agent a branch and a separate working directory. Use a pull request for every change. See [Team workflow](docs/TEAM.md) and [Current work](docs/STATUS.md).
