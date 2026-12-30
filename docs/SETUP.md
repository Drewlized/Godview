# Windows setup

## Build from source

Use Windows x64 and the .NET 10 SDK with Windows desktop support. The first restore needs access to NuGet. Run from the repository root in PowerShell.

```powershell
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o artifacts/program
pwsh -NoProfile -File tests/Offline.ps1
```

The build produces `artifacts/program/DrewOrbit.exe`. Offline checks build a disposable copy and redirect local settings. They do not establish live speech, browsing or takeover behavior.

## Install local models

The Windows x64 self-contained test package includes the .NET and native application runtimes. Speech and inference weights stay outside the package and Git. GODVIEW stores them under `%LOCALAPPDATA%\Drew Orbit\Models`.

1. Open **Settings → Audio devices** and choose **Install speech models**.
2. Select a Whisper option to install its additional model. The documented picker offers Automatic, tiny.en, small.en and large-v3-turbo.
3. Choose **Install Kokoro voice pack** for local voices. Windows System voice remains available without it.
4. Open **Settings → Models** and choose **Install Windows AI runtime**, then **Install or verify selected model**.

Model weights can require 1.55–36.1 GB of free space. Existing development assets beside the executable remain readable as a compatibility fallback. See [vision model sources](../src/strong-models.txt) and [speech model sources](../src/speech-models.txt) for pinned sources and check external licenses before redistribution.

## Interactive checks

Use a separate Windows test account or disposable VM. The standard app shares its single-instance ID and per-user settings with other GODVIEW builds.

## Related pages

- [Project overview](../README.md)
- [Verification status](STATUS.md)
- [Work queue](BACKLOG.md)
