# Coordinator-controlled Windows x64 preview acceptance procedure

**Status: specification only. No candidate package exists. No publishing, deployment or user retest is authorized.**

## Preconditions and ownership

- JUAMORROA owns updater architecture, package generation, installation recovery and startup investigation after the coordinator approves an exact branch, base SHA and reservation.
- W04 owns acceptance criteria and independent verification only. This procedure does not implement an updater or package installer.
- Coordinator supplies a disposable Windows x64 VM or runner with a stable GODVIEW installation already present. Record the stable installation directory, executable hashes, version/channel, registry/shortcut state, profile path and user data inventory before testing.
- Snapshot the VM and back up configuration. Never use the user's personal desktop or overwrite the stable installation.
- Candidate package must include signed release metadata, exact version, architecture, channel, file manifest and SHA-256 hashes. Signature and package integrity are verified before extraction.

## Side-by-side portable preview

1. Download candidate into a new isolated staging directory. Preserve raw response headers, final byte count, expected size, SHA-256 and resume metadata.
2. Verify package signature, version, channel, x64 architecture, file manifest and every file hash. Reject path traversal, absolute paths, duplicate case-insensitive Windows paths, alternate data stream paths, symlinks and unexpected executable files.
3. Extract to a new versioned preview directory beside, never inside, the stable installation. Do not modify stable binaries, registrations, shortcuts, services, scheduled tasks or profile.
4. Launch preview with an isolated profile root and explicit preview marker. Confirm the stable installation remains byte-identical and can still launch independently.
5. Verify startup health, configuration migration into the preview profile, model/voice settings visibility, audio device enumeration without capture, graceful shutdown and clean restart.
6. Verify preview removal deletes only preview-owned files and profile data explicitly created for the preview. Preserve stable installation, stable profile, user data and unrelated files.

## Updater failure and recovery matrix

| Scenario | Required evidence |
|---|---|
| Interrupted download | Partial bytes never activate; resume restarts at verified range or cleanly restarts; final hash matches. |
| Corrupted or tampered package | Signature/hash failure; no extraction or activation. |
| Wrong version/channel/architecture | Explicit rejection before install; stable version unchanged. |
| Insufficient storage | Preflight failure or rollback; stable files and profile unchanged. |
| Locked executable | Activation defers or fails safely; no partial overwrite. |
| Installation failure | Old version remains runnable; recovery log identifies failed phase. |
| Failed restart/health check | Automatic rollback to last known-good version; configuration remains readable. |
| Configuration migration | Preview copy is isolated; original config is retained and recoverable. |
| Portable preview launch | Preview path and profile remain side-by-side; stable installation unaffected. |
| Preview removal | Only manifest-owned preview files are removed; stable files, settings and user data preserved. |

## Acceptance evidence package

- Exact candidate commit, workflow run, package version/channel/architecture and artifact URL.
- Package signature verification and SHA-256 manifest.
- Before/after stable installation hashes and filesystem/registry/shortcut diff.
- Download/resume/corruption/storage/locked-file test logs.
- Install/restart/health-check/rollback logs.
- Configuration migration diff with secrets and personal data excluded.
- Portable preview launch, profile isolation and removal logs.
- Independent reviewer sign-off and coordinator authorization before any distribution.

**Acceptance is withheld until a real candidate package passes the full matrix in a disposable environment.**
