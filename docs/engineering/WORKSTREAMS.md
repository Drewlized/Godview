# Integrated engineering workstreams

- PR #14 card duration consensus is integrated from exact baseline `0dcfbf5` at `c24284c` and regression follow-up `7066a70`. Windows Release tests passed on the PR head; canonical push validation is enabled in `card-consensus.yml`.
- PR #15 final link dispatch revalidation is integrated at `2730140`, `072e92a` and `7c4f967`. Its stale source overlay was removed; the canonical workflow now runs both card-consensus and page-dispatch Chrome fixtures on the integrated tree.
- Audio dropdown styling is integrated at `5d15cff`; model installation and startup recovery are in the current application implementation.
- Luna owns canonical integration and runs Windows validation against each pushed exact source revision.
- LUNA-02 session `luna02-p003-20261229-a7d5` owns P0-03 filter regressions from `891f4d30df01198ff995c2a65cba5cbddb1741d6` on `work/luna-02/speaker-filter-20261229`; reserved paths: `src/SpeakerFilter.cs`, `tests/p0-03/`, `.github/workflows/p0-03-windows.yml`. Acceptance covers generated speech, non-speech, playback echo and overlap; real microphone acceptance stays pending.
