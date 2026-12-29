# Integrated inference integrity and load checks

PR #21 is integrated from the tested worktree through exact source review. It pins verified model files through server retirement, cancels sibling hash work on failure, retires timed out device scans, coalesces pending UI updates and reduces image serialization allocations.

The Windows workflow runs these tests and publishes the exact checked-out self-contained application. Its synthetic allocation and timing measurements do not claim real model or GPU throughput. Recheck real inference alongside physical audio on a Windows endpoint before release.

Luna owns canonical integration and verification.
