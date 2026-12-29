GODVIEW — Windows x64 development preview
=========================================

This archive contains the Windows application and its .NET desktop runtime.
It is a development artifact, not a signed production installer or automatic
update. It does not include separately provisioned speech/voice or local LLM
runtime assets. The exact source revision is in source-revision.txt.

IMPORTANT: Run this build only in a dedicated disposable Windows test account
or VM. Do not run it alongside your normal installation or overwrite its
program files. GODVIEW retains its existing per-user profile and single-instance
identifiers; a separate directory alone does not isolate those identifiers.

1. Extract the entire archive into a new directory in the test account.
2. Launch DrewOrbit.exe to open the app or DrewOrbit.exe --tray for idle startup.
3. Use Settings to choose audio endpoints and Voices to select a voice.
4. For full offline speech and inference, copy only approved runtime assets
   into the appropriate voice/ and engine/ directories beside the executable.
   See the repository README and pinned model manifest for requirements.
5. Quit using the tray menu or DrewOrbit.exe --quit in the same test account.

No administrator privileges, system-update changes, installer registration, or
automatic production deployment are requested by these instructions.

Build and testing evidence:
https://github.com/Drewlized/Godview/pull/13
