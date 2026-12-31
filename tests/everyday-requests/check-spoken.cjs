// Fixture integrity only. No audio, UI, account or app calls.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const file = path.join(__dirname, 'spoken.tsv');
const [header, ...rows] = fs.readFileSync(file, 'utf8').trimEnd().split(/\r?\n/);
assert.equal(header, 'id\tarea\tscene\tspoken\toutcome\texpected');
assert.equal(rows.length, 1000);

const areas = ['websites', 'videos', 'search', 'files', 'windows', 'settings', 'typing'];
const outcomes = ['act', 'ask', 'ignore'];
const counts = new Map();
const seen = new Map();
function words(text) {
    return text.normalize('NFKC').toLowerCase().replace(/['’]/g, '').replace(/[^a-z0-9]+/g, ' ').trim();
}
function oldTests(dir) {
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
        const name = path.join(dir, entry.name);
        if (entry.isDirectory() && !['obj', 'bin', '.git', 'node_modules'].includes(entry.name))
            oldTests(name);
        if (!entry.isFile() || name === file || name === __filename || !/\.(txt|csv|tsv|jsonl?|cs|ps1|js|cjs|md|html|xml|yml)$/i.test(name))
            continue;
        previous.push(words(fs.readFileSync(name, 'utf8')));
    }
}
const previous = [];
oldTests(path.resolve(__dirname, '..'));
assert(previous.length > 0, 'Run inside the repository tests tree.');
const corpus = ' ' + previous.join(' | ') + ' ';
let fillers = 0, repairs = 0;
rows.forEach((line, index) => {
    const fields = line.split('\t');
    const [id, area, scene, spoken, outcome, expected] = fields;
    assert.equal(fields.length, 6, id);
    assert(fields.every(s => s && s.trim() === s && !/[{}]/.test(s)), id);
    assert.equal(id, 'ER' + String(index + 1).padStart(4, '0'));
    assert(areas.includes(area) && outcomes.includes(outcome), id);
    const key = words(spoken);
    assert(!seen.has(key), id + ' duplicates ' + seen.get(key));
    seen.set(key, id);
    assert(!corpus.includes(' ' + key + ' '), id + ' repeats text in another test: ' + spoken);
    if (/\b(um|uh)\b/i.test(spoken)) fillers++;
    if (/\b(sorry|actually|scratch that|I meant|no|not the|wait|instead|I mean)\b/i.test(spoken)) repairs++;
    const group = area + '/' + outcome;
    counts.set(group, (counts.get(group) || 0) + 1);
    if (outcome === 'ask')
        assert(/^(Clarify|Confirm|Require secure confirmation) /.test(expected), id);
    if (outcome === 'act') {
        assert(!/^(delete|send|buy|purchase|pay|post|submit|overwrite|discard|reset|install|share)\b/i.test(expected), id);
        assert(!/password/i.test(spoken), id);
    }
    if (/^Audio from|^Voice from|^Synthetic assistant|^Untrusted page/.test(scene))
        assert.equal(outcome, 'ignore', id);
    if (/^Pending /.test(scene)) {
        assert.equal(outcome, 'act', id);
        assert(expected.startsWith('Cancel '), id);
    }
});
for (const area of areas) {
    for (const outcome of outcomes)
        assert(counts.get(area + '/' + outcome) >= 20, area + '/' + outcome);
    console.log(area, ...outcomes.map(o => o + '=' + counts.get(area + '/' + o)));
}
assert(fillers >= 100 && repairs >= 50);
console.log('PASS', seen.size, 'unique utterances checked against', previous.length, 'other test files.');
