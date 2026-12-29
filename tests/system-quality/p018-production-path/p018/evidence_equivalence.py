from __future__ import annotations

import argparse
import hashlib
import json
import subprocess
from pathlib import Path
from typing import Mapping

MANIFEST = "tests/system-quality/p018-production-path/integration-revision-manifest.json"
ALLOWLISTED_METADATA = {
    MANIFEST,
    "tests/system-quality/p018-production-path/engineering-backlog.md",
    "tests/system-quality/p018-production-path/native-collector-design.md",
    "tests/system-quality/p018-production-path/windows-x64-preview-acceptance.md",
}
CODE_SUFFIXES = {
    ".cs", ".xaml", ".csproj", ".props", ".targets", ".py", ".ps1",
    ".yml", ".yaml", ".toml", ".sh", ".cmd", ".bat", ".json",
}
SELF = "tests/system-quality/p018-production-path/p018/evidence_equivalence.py"


def git(*args: str) -> bytes:
    return subprocess.check_output(["git", *args], stderr=subprocess.STDOUT)


def tree_map(revision: str) -> dict[str, str]:
    raw = git("ls-tree", "-r", "-z", "--full-tree", revision)
    result: dict[str, str] = {}
    for entry in raw.split(b"\0"):
        if not entry:
            continue
        metadata, raw_path = entry.split(b"\t", 1)
        _mode, _kind, blob = metadata.decode("ascii").split()
        result[raw_path.decode("utf-8", "surrogateescape")] = blob
    return result


def tree_digest(tree: Mapping[str, str]) -> str:
    material = "\n".join(
        f"{path}\0{blob}"
        for path, blob in sorted(tree.items())
        if path not in ALLOWLISTED_METADATA
    ).encode("utf-8", "surrogateescape")
    return hashlib.sha256(material).hexdigest()


def metadata_reference_is_nonexecution(path: str, content: str, metadata_path: str) -> bool:
    if metadata_path not in content:
        return True
    if Path(path).suffix.lower() in {".yml", ".yaml"}:
        references = [line.strip() for line in content.splitlines() if metadata_path in line]
        # A negative Actions path filter excludes this metadata file from scheduling;
        # it does not load the file as a workflow input.
        return bool(references) and all(line.startswith("- '!") for line in references)
    return False


def metadata_is_not_an_execution_input(revision: str) -> bool:
    tree = tree_map(revision)
    for path in tree:
        if path in ALLOWLISTED_METADATA or path == SELF:
            continue
        if Path(path).suffix.lower() not in CODE_SUFFIXES:
            continue
        try:
            content = git("show", f"{revision}:{path}").decode("utf-8")
        except (UnicodeDecodeError, subprocess.CalledProcessError):
            continue
        for metadata_path in ALLOWLISTED_METADATA:
            if not metadata_reference_is_nonexecution(path, content, metadata_path):
                return False
    return True


def compare_tree_maps(
    base: Mapping[str, str],
    head: Mapping[str, str],
    allowlisted_metadata: set[str] | None = None,
) -> dict[str, object]:
    allowlist = ALLOWLISTED_METADATA if allowlisted_metadata is None else allowlisted_metadata
    changed = sorted(
        path for path in set(base) | set(head)
        if base.get(path) != head.get(path)
    )
    non_metadata = [path for path in changed if path not in allowlist]
    return {
        "equivalent": not non_metadata,
        "changed_paths": changed,
        "changed_executable_or_unapproved_paths": non_metadata,
    }


def evaluate(base_revision: str, head_revision: str) -> dict[str, object]:
    git("cat-file", "-e", f"{base_revision}^{{commit}}")
    git("cat-file", "-e", f"{head_revision}^{{commit}}")
    base = tree_map(base_revision)
    head = tree_map(head_revision)
    delta = compare_tree_maps(base, head)
    unreferenced = (
        metadata_is_not_an_execution_input(base_revision)
        and metadata_is_not_an_execution_input(head_revision)
    )
    equivalent = bool(delta["equivalent"]) and unreferenced
    return {
        "schema_version": 1,
        "base_revision": base_revision,
        "head_revision": head_revision,
        "equivalent": equivalent,
        "changed_paths": delta["changed_paths"],
        "changed_executable_or_unapproved_paths": delta["changed_executable_or_unapproved_paths"],
        "allowlisted_metadata_is_not_an_execution_input": unreferenced,
        "allowlisted_non_executable_paths": sorted(ALLOWLISTED_METADATA),
        "base_non_metadata_tree_sha256": tree_digest(base),
        "head_non_metadata_tree_sha256": tree_digest(head),
        "reason": (
            "All tracked file paths and blob identities except explicitly allowlisted documentation/manifest files are identical, "
            "and executable sources do not consume those files; the manifest is mentioned only by a negative workflow path filter."
            if equivalent else
            "At least one executable, dependency, fixture, acceptance, workflow or unapproved tracked input differs, "
            "or an allowlisted file is consumed by executable code/workflow. A full fresh validation is required."
        ),
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--manifest", default=str(Path(__file__).resolve().parents[1] / "integration-revision-manifest.json"))
    parser.add_argument("--base")
    parser.add_argument("--head", default="HEAD")
    parser.add_argument("--report")
    args = parser.parse_args()
    manifest = json.loads(Path(args.manifest).read_text(encoding="utf-8"))
    base = args.base or manifest.get("latest_executable_validation_candidate_sha")
    if not isinstance(base, str) or not base:
        raise SystemExit("No exact base validation SHA is recorded in the manifest.")
    result = evaluate(base, args.head)
    rendered = json.dumps(result, indent=2, sort_keys=True) + "\n"
    print(rendered, end="")
    if args.report:
        destination = Path(args.report)
        destination.parent.mkdir(parents=True, exist_ok=True)
        destination.write_text(rendered, encoding="utf-8")
    # Non-equivalence is a valid finding, not a green test result.
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
