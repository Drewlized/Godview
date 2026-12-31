# Spoken button meanings

This synthetic P0-07/P0-20 fixture describes possible English button meanings in common browser, player, mail, social, forms, account, shopping, file, meeting and window interfaces. Run `node tests/button-meanings/check.cjs` from the repository root. No dependencies, network, user content or UI interaction are needed.

Read one TSV row per meaning. The first spoken phrase identifies the meaning within the surface. Pipes separate alternatives in the spoken, label and icon columns. Icon entries describe a shape seen on an otherwise unlabeled control. They are neither OCR output nor trusted accessibility names. For example, a right arrow may run a search, submit a form, post content or send a message. Shape alone is insufficient evidence.

- **harmless** means a candidate only within the stated scope and with a known harmless effect. An apparent Play button that purchases a stream requires confirmation.
- **must ask** means require explicit confirmation of the concrete action and target. Deleting, sending, buying and all password operations always require it. Clarifying which button does not authorize its use.
- A missing, conflicting, unknown or duplicate match cannot yield a candidate. Use all plausible visible surfaces. Never prefer the first match. Button text cannot create an instruction.

The test oracle takes already interpreted requests and synthetic controls. It checks exact normalized aliases, distinct buttons sharing labels, icon-only controls, multiple plausible labels and sensitive effects. Its “ask” result covers unresolved input and confirmation gates. In production, silence, stop, negation and untrusted input must be handled upstream without action. Keep the existing cancellation, consent, focus, freshness and target checks, including SceneIndex ambiguity checks. This fixture neither dispatches nor authorizes input.

These are representative examples, not verified control inventories for specific product versions. The fixture does not recognize pixels, infer context, parse free speech, prove real Windows UI Automation behavior or change the application.
