# GODVIEW for Windows

![GODVIEW animated blue vortex banner](docs/assets/vortex-animated.gif)

## What is GODVIEW?

**GODVIEW is a local-first Windows assistant designed to help you work with your desktop through voice and text.** It combines on-device speech recognition, screen context and local AI inference in a floating overlay.

![GODVIEW overview showing voice and text, screen context, and local intelligence](docs/assets/overview.svg)

You can ask for help in natural language while keeping the assistant close at hand. Supported models and runtime assets are installed separately. The project tracks which desktop workflows have been verified and which still need testing.

| Capability | What it provides |
|---|---|
| Voice and text | Speak or type requests through the assistant interface. |
| Screen context | Use information from the current desktop to interpret a request. |
| Local intelligence | Run supported models on the Windows machine. |

For the intended experience and release criteria, see [Product goal](docs/GOAL.md). For measured results and limitations, see [Status](docs/STATUS.md).

## Explore the project

| I want to | Open |
|---|---|
| Set up and build GODVIEW | [Windows setup](docs/SETUP.md) |
| Understand the product goals | [Goal and release rules](docs/GOAL.md) |
| See current verification results | [Status](docs/STATUS.md) |
| Find unfinished work | [Roadmap](docs/ROADMAP.md) · [Backlog](docs/BACKLOG.md) |
| Contribute or work with an AI agent | [Engineering instructions](AGENTS.md) |
| Find research and implementation goals | [Research and roadmap](docs/RESEARCH-AND-ROADMAP.md) |
| See how perception and models connect | [Visual guides](docs/VISUAL-GUIDES.md) |
| Measure progress toward Skydive | [Skydive scorecard](docs/SKYDIVE-SCORECARD.md) |
| Give an AI the engineering directive | [Complete engineering prompt](docs/ENGINEERING-PROMPT.md) |

## Build on Windows

Install the .NET 10 SDK with Windows desktop support, then run from the repository root.

```powershell
dotnet publish src/DrewOrbit.csproj -c Release -r win-x64 --self-contained false -o artifacts/program
pwsh -NoProfile -File tests/Offline.ps1
```

The executable is written to `artifacts/program/Godview.exe`. Speech and inference models are provisioned separately. See [Windows setup](docs/SETUP.md) for first launch and model installation.

## Project layout

| Location | Contents |
|---|---|
| [src](src/) | Windows application source and model manifests |
| [tests](tests/) | Offline checks and focused test fixtures |
| [docs](docs/) | Goals, setup, status and engineering guidance |
| [packaging](packaging/) | Packaging material |

For the documentation map, open [Start here](START-HERE.md) or [Documentation map](docs/). The program is `Godview.exe` and its data is in `%LOCALAPPDATA%\Godview`. The project file and the namespace still have the old name DrewOrbit. Data from a version with that name is carried over at the first start, see `src/OldName.cs`.

[Static banner](docs/assets/vortex-banner.png) · [GODVIEW mark](docs/assets/godview-mark.png)

The [shared development guide](AGENTS.md) describes the verification workflow.
