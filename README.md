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

## First launch and local models

The Windows x64 self-contained test package includes the .NET and native application runtimes. Speech and inference weights stay outside the package and Git. GODVIEW stores them under `%LOCALAPPDATA%\\Drew Orbit\\Models` and verifies HTTPS downloads against pinned sizes and SHA-256 values before installing them.

Open **Settings → Audio devices** and choose **Install speech models** to provision the English streaming recognizer, Parakeet final decoder, Silero speech gate and compact Whisper model. Choose a Whisper option in the same screen to install its additional model. The verified picker offers Automatic, tiny.en, small.en and large-v3-turbo. **Install Kokoro voice pack** adds local voices; Windows System voice remains available without it.

Open **Settings → Models** and choose **Install Windows AI runtime**, then **Install or verify selected model**. This installs the pinned llama.cpp Windows Vulkan runtime and selected local vision model. Model weights can require 1.55–36.1 GB of free space. Existing development assets beside `DrewOrbit.exe` remain readable as a compatibility fallback.

Use a separate Windows test account or disposable VM for interactive checks. The standard app uses the same single-instance ID and per-user settings as other Godview builds. See `src/strong-models.txt` and `src/speech-models.txt` for pinned model sources; check external licenses before redistribution.

## Working together

Each teammate clones the same public repository and opens their own clone in the desktop app. Give each independent agent a branch and a separate working directory. Use a pull request for every change. See [Team workflow](docs/TEAM.md) and [Current work](docs/STATUS.md).
