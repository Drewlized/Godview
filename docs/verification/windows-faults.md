# Faults reported in comparable Windows assistants

Checked at 53500fbce426951145742d76d06d386b0f3861a6 on Windows 11 x64 with .NET SDK 10.0.405, an
NVIDIA and an Intel graphics adapter and three displays. Everything ran on a
private desktop with a disposable settings folder. No microphone, speaker, real
pointer or screen capture was used, and the installed app was not run.

| Fault, most harmful first | Result | How we know |
|---|---|---|
| 6. Unusual microphones | Two faults fixed. Device conversion not testable | See below |
| 1. Global input hook stalls or dies | Not present | None of the 556 native imports in the 18 managed files that ship is a Windows hook or an input block. While GODVIEW drags or draws, it asks for a copy of the mouse input (raw input). Windows never waits for that, so it can’t stall the mouse. Takeover polls GetLastInputInfo and the shortcut uses RegisterHotKey |
| 8. First-run setup repeats | Not present | The real Restore and Save were run across repeated starts. See below |
| 4. Handles or memory grow | Not present in these cycles | See the table below |
| 3. Full-screen or elevated target | Elevated: refused. Real full-screen game: not testable | Six of six system processes are refused by the ownership check. Its message is "Godview cannot control elevated or protected apps." One wording gap is listed below |
| 5. Overlay becomes an opaque band | Not present for simulated changes | Display, scale, composition, theme, color and settings messages were sent to every overlay window. Caption, pointer, guide, numbers and 12 edge lights kept their transparency mode. Real display and driver resets, and the pixels on screen, were not tested |
| 7. Hidden or locked pointer | Not present in the takeover logic. Real game not testable | Input with an unmoved pointer counts as a takeover, and an unreadable pointer stops the task. Desktop control never moves the real pointer |
| 2. Two graphics adapters | Not present in the tested paths. Screen capture not testable | Capture uses GDI for each display and names no adapter. Memory budgets are matched by adapter name, and duplicate names give no budget. The orb rendered with hardware and software and was read back through ordinary memory |

## Microphones

GODVIEW asks Windows for 48 kHz 16-bit stereo or 16 kHz 16-bit mono. Four or
eight channels, 24-bit and float are converted by Windows before GODVIEW sees
them. That conversion needs a real device, so it was not tested.

| Tone through Input48, relative to the input | Before | After |
|---|---:|---:|
| 200, 1000 and 3000 Hz on both channels | 0.00 to -0.03 dB | same |
| 12 kHz heard as 4 kHz | -61.3 dB | same |
| 1 kHz on one channel only | -6.1 dB | same |
| 1 kHz, second channel inverted | -180 dB (silent) | 0.0 dB |
| 1 kHz, second channel inverted and 10% weaker | -26.1 dB | 0.0 dB |

Input48 now moves to the louder channel after the average has nearly vanished
for 50 ms. The start of the first word can be lost on such a microphone. An
ordinary stereo signal with a delay and separate noise is still averaged. Push
to talk opens 16 kHz mono first, where Windows does the mixing, so this fix
does not reach it there. A microphone with one live channel stays 6 dB low.

The level check, voice enrollment and speech comparison opened only 16 kHz
mono, so a microphone that refuses it failed there although recognition would
fall back. This was found by reading the code. They now use the same fallback.
A simulated refusal selects 48 kHz once, and a busy device is not retried.

## Setup

There is no setup wizard. A one-line notice appears while required speech files
are missing, and it goes away once they are present, on three starts in a row.
Cancelled, interrupted and failed downloads are remembered and start nothing.
An interrupted save keeps the old settings, and a damaged file is reported and
not overwritten. Someone who cancels voice setup and only types still sees the
notice at each start.

## Handles and memory

Each row is a separate process, after a warm-up of a quarter as many cycles.
Memory is private MiB at the start and at the end.

| Window | Cycles | GDI | USER | Private MiB | Working set MiB |
|---|---:|---:|---:|---:|---:|
| Caption | 3000 | 78 > 78 | 73 > 72 | 81.8 > 76.3 | 146.5 > 141.7 |
| Pointer | 5000 | 76 > 76 | 68 > 67 | 78.4 > 73.5 | 141.9 > 138.1 |
| Guide arrow | 1500 | 70 > 70 | 67 > 66 | 83.3 > 77.1 | 149.2 > 144.5 |
| Number labels | 800 | 70 > 70 | 64 > 63 | 82.3 > 76.4 | 147.0 > 142.5 |
| Display label | 600 | 70 > 70 | 67 > 66 | 82.2 > 79.4 | 148.3 > 148.7 |
| Display shape | 600 | 70 > 70 | 67 > 67 | 92.5 > 73.8 | 153.2 > 140.4 |
| Edge lights, 12 windows | 40 | 101 > 101 | 65 > 64 | 198.2 > 193.9 | 188.6 > 185.1 |
| Orb | 120 | 78 > 78 | 68 > 68 | 146.3 > 128.7 | 173.7 > 167.1 |
| Tray icon and menu | 200 | 67 > 67 | 65 > 65 | 98.7 > 88.6 | 148.9 > 150.3 |

An earlier edge light run read 167 GDI handles and failed. WPF returns a closed
window's bitmaps a moment later, so the check now waits for the count to
settle. It then read 101 at every quarter in three runs.

Memory is read after a forced collection. These are minutes of fast cycles, not
hours of use. The full app was not left running. A private desktop has no
taskbar, so the tray icon was created but never registered with one.

Two observations need a check on a normal desktop:

- Building the 12 edge lights took 1.0 to 1.3 s on average on the window thread, while
  other work was using this PC. That would delay the window when listening starts.
- On an empty private desktop each new topmost window waited 2 s. It stopped
  once the process had a window of its own, as the app always has.

## Suggested wording change

Desktop.RequestedTarget answers "Point inside an available app and ask me to
click there." when the pointer is over an elevated window. It should give the
elevated reason instead. Desktop.cs was left alone because others are editing it.

## Run again

- `pwsh -NoProfile -File tests/WindowsFaults.ps1 -Part quick`: 71 checks passed.
- `pwsh -NoProfile -File tests/WindowsFaults.ps1 -Part soak`: each kind of window
  passed. Add `-Only "guide arrow" -Scale 2` for one kind and more cycles.
- `python tests/p0-02/check.py` passed. Its check that opposite channels cancel
  now expects them to be heard.
- `pwsh -NoProfile -File tests/Offline.ps1`: 394 checks passed.
- `dotnet build src/DrewOrbit.csproj -c Release --no-incremental`: no warnings or errors.
