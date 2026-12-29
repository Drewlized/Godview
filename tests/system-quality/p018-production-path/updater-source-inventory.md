# P0-04 updater source inventory and acceptance architecture notes

**W04 acceptance research only. JUAMORROA owns updater architecture, package generation, installation recovery and startup investigation. No competing updater implementation is authorized or present in this change.**

## Repository findings

- `src/UpdateCheck.cs` opens Windows Settings > Windows Update and can initiate an OS update scan. It is not a GODVIEW application updater.
- The inspected application source has no app-release discovery manifest, package downloader, package signature/hash verifier, staging/activation mechanism, installer transaction, restart health-check or rollback engine.
- No current updater implementation was found under `src/`, and no signed Windows x64 preview package is available.
- JUAMORROA's proposed reservation is `src/AppUpdates.cs`, `src/AppVersion.cs`, `packaging/windows/`, `tests/app-updater/`, and `.github/workflows/app-package.yml`, based on `be44d150c1b5945b178f6fccf1c240ef05e9a05e`. Branch/claim creation remains subject to coordinator approval. W04 has not modified these paths.

## Architecture choices for the assigned owner

1. **MSIX + App Installer** — appropriate if the current WPF application can be packaged with a stable package identity, publisher and version. A stable HTTPS `.appinstaller` file can reference signed release packages and define update checks. A standalone MSIX attached to a GitHub release does not itself configure automatic updates. The `ms-appinstaller:` one-click URI protocol is disabled by default on most Windows installations; direct download/open of the `.appinstaller` file is the supported default path. See Microsoft Learn: [App Installer overview](https://learn.microsoft.com/en-us/windows/msix/app-installer/app-installer-file-overview), [automatic updates and repair](https://learn.microsoft.com/en-us/windows/msix/app-installer/auto-update-and-repair--overview).
2. **MSI/EXE installer** — may fit if the application needs unpackaged WPF deployment or custom installation behavior. Windows Installer normally creates a rollback script and preserves deleted files until successful completion. Custom actions that mutate external state require explicit rollback handling. Restart Manager can identify processes holding files and reduce unnecessary restarts. See [installation mechanism](https://learn.microsoft.com/en-us/windows/win32/Msi/installation-mechanism), [rollback installation](https://learn.microsoft.com/en-us/windows/desktop/msi/rollback-installation), and [Restart Manager](https://learn.microsoft.com/en-us/windows/desktop/rstmgr/about-restart-manager).
3. **Portable ZIP preview** — a separate side-by-side build with a dedicated profile root. It must not modify the stable install, registrations, shortcuts, services, scheduled tasks or stable profile. It is not an update mechanism.

W04 is not selecting among these architectures. The decision belongs to JUAMORROA and the coordinator after package and reservation review.

## Non-negotiable package integrity and recovery

- Release metadata binds product, version, channel, architecture, publisher/package identity, minimum OS, package size and SHA-256 digest.
- Verify signature trust and package digest before extraction or activation. Reject wrong publisher, channel, architecture, version, hash, signature, path traversal, duplicate case-insensitive paths and unexpected executable content.
- Keep signing keys out of the repository and ordinary CI logs. Use a protected certificate store, HSM or managed signing service. Sign and timestamp every executable artifact (application EXE, DLLs, installer, scripts, updater and helper binaries), not only the top-level package. See [MSIX signing](https://learn.microsoft.com/en-us/windows/msix/package/signing-package-overview) and [SignTool](https://learn.microsoft.com/en-us/windows/win32/seccrypto/using-signtool-to-sign-a-file).
- Separate download, verify, stage, activate, health-check and commit phases. A failed phase must leave the previous stable version runnable.
- Handle partial downloads, server range/ETag mismatch, corrupted or tampered packages, insufficient storage, locked binaries, failed restart, failed health-check, interrupted migration and rollback.
- Keep user configuration and data outside versioned binaries. Migrations must be versioned, repeatable, backed up and reversible or forward-compatible. MSIX downgrade can install an earlier package version, but data changes made by the newer version are not automatically undone; migration rollback therefore remains an application responsibility. See [MSIX downgrade behavior](https://learn.microsoft.com/en-us/windows/msix/desktop/managing-your-msix-deployment-downgrading).
- Record exact before/after version, package identity, install path, profile path, file manifest, signature result, health-check and rollback evidence.

## Portable preview acceptance

1. Start from a disposable Windows x64 VM with a known-good stable installation and record its binary hashes, registrations, shortcuts and profile inventory.
2. Download and verify the preview package before extraction.
3. Extract to a new versioned sibling directory; launch with a separate preview profile root.
4. Confirm stable files, registrations, shortcuts and stable user settings are unchanged and the stable app still launches.
5. Test startup, settings visibility, device enumeration without capture, shutdown and restart. No model or microphone activation unless separately authorized.
6. Remove only preview-owned files and profile data. Confirm the stable installation and user data remain intact.

The executable matrix is in `application-defect-scenarios.json`; the user-facing acceptance procedure is in `windows-x64-preview-acceptance.md`. Both remain specification-only until JUAMORROA supplies an exact candidate package and authorized test environment.
