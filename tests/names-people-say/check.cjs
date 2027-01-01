const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const lines = fs.readFileSync(path.join(__dirname, 'names.tsv'), 'utf8').trimEnd().split(/\r?\n/);
assert.equal(lines.shift(), 'name\tofficial_url\tspoken\tmishearing\task');
assert.equal(lines.length, 300);
const normalize = text => text.trim().toLowerCase().replace(/\s+/g, ' ');
const rows = lines.map(line => {
    const fields = line.split('\t');
    assert.equal(fields.length, 5);
    const [name, address, spoken, misheard, ask] = fields;
    const url = new URL(address);
    assert.equal(url.protocol, 'https:');
    assert.match(url.hostname, /^[a-z0-9.-]+\.[a-z]{2,}$/);
    assert.equal(url.username + url.password + url.port + url.search + url.hash, '');
    const forms = [name, ...spoken.split(','), misheard].map(normalize);
    assert.ok(forms.every(Boolean) && forms.length >= 3);
    assert.equal(new Set(forms).size, forms.length, name);
    const flagged = new Set(ask.split(',').map(normalize));
    for (const form of flagged) assert.ok(forms.includes(form), form);
    assert.ok(flagged.has(normalize(misheard)));
    return {name, address, forms, flagged};
});
for (const key of ['name', 'address']) {
    assert.equal(new Set(rows.map(r => normalize(r[key]))).size, rows.length);
}

// Fixture oracle only. A unique name can suggest a destination but grants no action.
function lookup(raw, catalog, action = 'identify') {
    if (action !== 'identify') return 'ask';
    const key = normalize(raw);
    const hits = catalog.filter(r => r.forms.includes(key));
    if (!hits.length) return 'unknown';
    if (hits.length > 1 || hits[0].flagged.has(key)) return 'ask';
    return hits[0].name;
}

const forms = new Set(rows.flatMap(r => r.forms));
const reversed = [...rows].reverse();
let collisions = 0, checks = 0;
function check(text, expected, action) {
    for (const order of [rows, reversed]) {
        assert.equal(lookup(text, order, action), expected, text);
        checks++;
    }
}
for (const form of forms) {
    const owners = rows.filter(r => r.forms.includes(form));
    if (owners.length > 1) {
        collisions++;
        assert.ok(owners.every(r => r.flagged.has(form)), form);
    }
    check('  ' + form.toUpperCase().replaceAll(' ', '   ') + ' ', owners[0].flagged.has(form) ? 'ask' : owners[0].name);
}
for (const term of ['mail', 'maps', 'prime', 'ps', 'google', 'visual studio', 'studio', 'copilot', 'obs', 'cloud', 'get hub', 'read it']) check(term, 'ask');
for (const text of ['', 'git', 'gmail.evil.invalid', 'open gmail', 'do not open gmail', 'send via gmail', 'stop']) check(text, 'unknown');
check('github', 'GitHub');
check('insta', 'Instagram');
check('vs code', 'Visual Studio Code');
for (const action of ['delete', 'send', 'buy', 'password']) check('github', 'ask', action);
console.log(rows.length, 'destinations,', forms.size, 'distinct forms,', collisions, 'shared forms,', checks, 'lookup checks passed');
