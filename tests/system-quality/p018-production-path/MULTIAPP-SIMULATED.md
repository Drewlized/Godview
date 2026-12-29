# Multi-application workflow fixtures (simulated)

Four executable simulated workflows use localhost content and temporary directories only. Each checkpoint records expected and independently read-back actual state; mismatch raises immediately and exact output file lists detect unintended side effects.

- Browser → Notepad: synthetic browser heading to a temporary Notepad.txt file. Notepad UI is not launched.
- Explorer → editor: synthetic Downloads file to temporary Editor output. Neither native application is launched.
- Browser download → Explorer: localhost-only download, file hash readback and exact Downloads contents.
- Correction during app switch: plan generation is incremented during simulated switching; stale queued dispatch is rejected and only replacement plan is accepted.

These are executable simulated integration tests, not native Windows UIA tests and not production-path verified. Next adapter should run equivalent checkpoints in a disposable Windows VM with per-process identity and file-system auditing.
