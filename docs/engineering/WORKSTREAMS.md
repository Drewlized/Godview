# Integrated engineering workstreams

- PR #14 card duration consensus is integrated from exact baseline `0dcfbf5` at `c24284c` and regression follow-up `7066a70`. Windows Release tests passed on the PR head; canonical push validation is enabled in `card-consensus.yml`.
- PR #15 final link dispatch revalidation is integrated at `2730140`, `072e92a` and `7c4f967`. Its stale source overlay was removed; the canonical workflow now runs both card-consensus and page-dispatch Chrome fixtures on the integrated tree.
- Audio dropdown styling is integrated at `5d15cff`; model installation and startup recovery are in the current application implementation.
- Luna owns canonical integration and runs Windows validation against each pushed exact source revision.
