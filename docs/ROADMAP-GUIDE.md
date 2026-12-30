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

The consistency check validates IDs, status fields and required evidence references. It does not execute the recorded tests or establish that the behavior works. Run the relevant application checks and inspect their results before changing a checkbox. The roadmap workflow checks consistency on relevant changes.
