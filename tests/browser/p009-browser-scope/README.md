# P0-09 — Browser scope

Session web-2ebabb2b16f5. Baseline 50d31b2b3ca8ead9e1f31251b9170eb74a74598a.

Isolated disposable-browser regression work. No external website, account, model or microphone is used. Production routing is read-only until overlapping intent ownership is coordinated.

Initial hypothesis: the Wikipedia-specific search predicate may accept a request explicitly directed to the web or another site when Wikipedia is active. The typed handler evaluates the Wikipedia route before its explicit web-search exclusion. Reproduce with the actual baseline predicates before proposing a fix.

Expected scope: this directory and a dedicated P0-09 Windows CI workflow. PR #5 remains separate.
