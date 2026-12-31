# Roadmap verification

The [roadmap](ROADMAP.md) is generated from [backlog acceptance criteria](BACKLOG.md) and [evidence records](roadmap-evidence.json). Check it at the start of a task and update it after verifying a result.

## Record evidence

Add a record keyed by the backlog ID. Set `status` to `open`, `in-progress` or `verified`. For a verified item, include `scope` set to `integrated`, the full application `revision`, a `checks` array of commands or documented manual checks, the `result`, `limitations` and a repository-relative `evidence` file path.

Use `in-progress` for a fixture pass, partial implementation or an untested physical-device scenario. Link the evidence and explain which acceptance criteria remain. A successful build alone cannot establish a user-visible outcome.

## Update the dashboard

```powershell
node tools/roadmap.cjs
node tools/roadmap.cjs --self-test
node tools/roadmap.cjs --check
```

The consistency check validates IDs, status fields and the local file for each supplied evidence link, including additional records. For section links, use a plain Markdown heading beginning with `#` through `######`. The checker follows [GitHub section naming](https://docs.github.com/en/get-started/writing-on-github/getting-started-with-writing-and-formatting-on-github/basic-writing-and-formatting-syntax#section-links) for those headings, including numbered duplicates. It ignores headings inside fenced examples. Keep linked headings free of inline formatting, HTML anchors and embedded links. The roadmap links to the primary evidence and the last appended linked record when the two differ. Append new evidence in recording order. It does not execute the recorded tests or establish that the behavior works. Run the relevant application checks and inspect their results before changing a checkbox. The roadmap workflow checks consistency on relevant changes.

## Find Windows targeting evidence

For a push, pass the full commit SHA and explicit event `push` to the GitHub connector's `fetch_commit_workflow_runs`. If the response is empty, cross-check [main Actions history](https://github.com/Drewlized/Godview/actions?query=branch%3Amain) by head SHA, event and workflow path. For manual runs use `workflow_dispatch`. An empty filtered lookup alone cannot establish a missing run.

At `d6c1f8e0bbe303106485e0079a05833dcbc8d6d5` the connector returned zero results with event omitted and two with push specified. [The targeting job](https://github.com/Drewlized/Godview/actions/runs/52743236922/job/163241453416) passed 207 offline checks including one-pixel movements. Check the path filter in [the workflow](../.github/workflows/card-targeting-offline.yml) before expecting a new run.

For current runs read both job conclusions and logs. The offline job reports synthetic two-card timings in milliseconds, exact decisions and cache hits. The Chrome job requires an empty hosted session and temporary account. Record the destination and click count for the stable page and each acknowledged change. A green build alone cannot verify dispatch. Keep physical multi-display and microphone acceptance separate.
