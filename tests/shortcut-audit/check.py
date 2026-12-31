"""Check the audit against a local copy of the pinned catalog without sending input."""
import csv
import hashlib
import sys
from collections import Counter
from pathlib import Path
from urllib.parse import urlsplit

root = Path(__file__).resolve().parents[2]
report = (root / 'docs/verification/shortcut-audit.md').read_text(encoding='utf-8')
catalog = Path(sys.argv[1]).read_text(encoding='utf-8')
digest = 'bfb6d855c70a96918860350c475fa722b9fe9aa543728d1b8f4841edff817556'
if hashlib.sha256(catalog.encode()).hexdigest() != digest:
    sys.exit('Expected the PR #40 catalog at 9ff02bd4.')
source = list(csv.DictReader(catalog.splitlines(), delimiter='\t'))
rows = [line for line in report.splitlines() if line.startswith('| ')][1:]
if len(rows) != len(source) or len(rows) != 238:
    sys.exit('Catalog and report must both have 238 data rows.')
counts = Counter()
for line, (item, entry) in enumerate(zip(source, rows), 2):
    parts = [field.strip() for field in entry.strip('|').split('|')]
    number, target, action, keys, verdict, note, link = parts
    if (number, target, action, keys) != (str(line), item['name'], item['action'], '`' + item['keys'] + '`'):
        sys.exit(f'Mismatched entry on catalog line {line}')
    if verdict not in ('correct', 'wrong', 'not found') or (verdict != 'correct' and not note):
        sys.exit(f'Missing verdict or explanation on line {line}')
    url = urlsplit(link[7:-1])
    if not (link.startswith('[Help](https://') and link.endswith(')') and url.hostname):
        sys.exit(f'Malformed documentation link on line {line}')
    counts[verdict] += 1
for verdict, count in counts.items():
    if f'{count} {verdict}' not in report.splitlines()[2]:
        sys.exit('Summary does not match verdicts')
print(f'{len(rows)} rows matched. {dict(counts)}')
