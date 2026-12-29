# GODVIEW expert escalation ledger

**Purpose:** Reserve specialist-model usage for genuinely difficult problems while the primary lead engineer completes routine and substantial engineering independently.

**Canonical writer:** Primary lead engineer on `integration/lead-audio-baseline-20261229`. Specialist reviews are advisory; the lead integrates and verifies all changes.

## Escalation entry template

Copy this section for each issue that meets the escalation criteria in [AGENTS.md](../../AGENTS.md).

### [ID] — [short title]

- **Priority:** P0 / P1 / P2
- **Status:** Investigating / Ready for specialist / Specialist review / Integrated / Verified / Closed
- **Branch and exact SHA:**
- **Affected files and methods:**
- **User-visible impact:**
- **Minimal reproduction:** exact commands, fixture and expected/actual behavior
- **Evidence:** failing test names, relevant log excerpts, CI URL, artifact IDs and checksums
- **Measurements:** baseline/candidate, workload, sample count, p50/p95/p99/max and resource metrics where relevant
- **Attempts:** distinct approaches tried and why each failed
- **Research:** authoritative documentation/upstream sources already reviewed
- **Competing hypotheses:**
- **Specific questions for specialist:**
- **Proposed bounded correction:**
- **Acceptance criteria:** positive controls, negative controls and exact verification commands
- **Next executable action:**

## Rules

- Do not add routine bugs that the lead can reasonably fix.
- Escalate after three substantive distinct failed approaches, or sooner for serious architectural, concurrency, native-lifetime, security or data-integrity uncertainty.
- An escalation never suspends independent engineering.
- Never include credentials, tokens, private user data or secrets.
- Specialist output is not accepted until reviewed, integrated and tested by the lead.
- Keep exact source revisions and artifact provenance so the specialist does not need to rediscover context.
- Close entries only with reproducible evidence.
