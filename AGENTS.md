# Godview development

Read README.md and docs/STATUS.md first. Keep work on a dedicated branch. Coordinate ownership of Popup.cs and Verify.cs with the integrator. Preserve the technical IDs used by existing installations. Keep model processing local unless a task explicitly authorizes a different provider.

Build the Release target and run tests/Offline.ps1. A successful build is only the first check. For UI changes, use an isolated test account or private desktop and verify the actual resulting state. Validate that uncertain matches do not click. Do not interact with live accounts or publish user-specific data. In the pull request include reproduction steps, affected files, before and after results, and known limits.
