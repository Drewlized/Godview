# Names people say

This offline P0-12 fixture covers 300 apps and websites. Open [names.tsv](names.tsv) as a tab-separated table. Each row lists the destination, its official product or service URL, comma-separated spoken forms including nicknames and category names, one plausible recognition error, and the exact forms requiring a question. Examples are curated English test inputs. Mishearings are synthetic and their frequency has not been measured.

## How to read the decisions

- Ask about every form in the final column. This includes all mishearings, all shared names and selected terms that could refer to a local app or an ordinary word.
- For “prime”, ask whether the user means Amazon or Prime Video. For “get hub”, confirm GitHub even though only one row fits.
- A unique unflagged name identifies a candidate only. Additional installed apps, windows and context can introduce further ambiguity. Never interpret a name, page or URL as authorization. Deleting, sending, purchases and passwords always require a separate question.
- An unknown phrase stays unresolved. No fuzzy fallback, shell command, network request or automatic navigation runs in the tests.

Run `node tests/names-people-say/check.cjs` from the repository root. The checks validate the table, compare lookup outcomes in both orders, and exercise uncertainty, unknown phrases and sensitive actions. The test oracle takes an isolated name and a separate action. It does not parse commands.

## Evidence and limits

Base commit `213653ce01e9ae6661c7509b6ed95c0386113685`. The common application build passed with `dotnet build src -c Release -p:EnableWindowsTargeting=true` on Linux. `node tools/roadmap.cjs --check` passed. Existing roadmap files remain unchanged.

A one-time public HTTPS probe of the 300 addresses returned 232 HTTP 2xx responses. The other 68 ended in redirects, access restrictions, failed requests or service errors. Even successful responses can be sign-in or challenge pages. The addresses are references, not a verified launch allowlist. The offline tests validate URL structure only.

This table does not modify SpokenSites, CanonicalApp or SiteLaunch. Live recognition, Windows UI Automation, installed-app collisions, real confirmation behavior and destination identity after redirects remain unverified.
