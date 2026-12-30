# GODVIEW for Windows

![GODVIEW animated blue vortex banner](docs/assets/vortex-animated.gif)

GODVIEW is a Windows voice and text assistant with local inference, a floating overlay and on-device speech recognition.

## Explore the project

| I want to | Open |
|---|---|
| Set up and build GODVIEW | [Windows setup](docs/SETUP.md) |
| Understand the product goals | [Goal and release rules](docs/GOAL.md) |
| See current verification results | [Status](docs/STATUS.md) |
| Find unfinished work | [Backlog](docs/BACKLOG.md) |
| Contribute or work with an AI agent | [Engineering instructions](AGENTS.md) |

## Build on Windows

Install the .NET 10 SDK with Windows desktop support, then run from the repository root.

```powershell
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o artifacts/program
pwsh -NoProfile -File tests/Offline.ps1
```

The executable is written to `artifacts/program/DrewOrbit.exe`. Speech and inference models are provisioned separately. See [Windows setup](docs/SETUP.md) for first launch and model installation.

## Project layout

| Location | Contents |
|---|---|
| [src](src/) | Windows application source and model manifests |
| [tests](tests/) | Offline checks and focused test fixtures |
| [docs](docs/) | Goals, setup, status and engineering guidance |
| [packaging](packaging/) | Packaging material |

For the documentation map, open [Start here](START-HERE.md) or [Documentation map](docs/). The application retains the DrewOrbit assembly name and Drew Orbit data folder for compatibility with existing settings.

[Static banner](docs/assets/vortex-banner.png)
