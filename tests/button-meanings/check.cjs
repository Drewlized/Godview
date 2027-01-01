// Offline expectations only. A match is not permission to act.
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const [header, ...lines] = fs.readFileSync(path.join(__dirname, "meanings.tsv"), "utf8").trimEnd().split(/\r?\n/);
assert.equal(header, "surface\tspoken\tlabels\ticons\tpolicy");
const norm = s => s.trim().toLowerCase().replace(/\s+/g, " ");
const words = s => s.split("|").map(norm);
const rows = lines.map(line => {
    const parts = line.split("\t");
    assert.equal(parts.length, 5, line);
    const [surface, spoken, labels, icons, policy] = parts;
    for (const field of [spoken, labels, icons]) {
        assert.ok(words(field).every(Boolean), line);
        assert.equal(new Set(words(field)).size, words(field).length, line);
    }
    assert.ok(surface && words(spoken).length >= 2 && words(labels).length >= 2, line);
    assert.ok(["harmless", "must ask"].includes(policy), line);
    if (/password|buy|pay now|delete|send |purchase|install|submit|discard|wipe|empty trash|overwrite|share file|share screen/i.test(spoken))
        assert.equal(policy, "must ask", line);
    return {surface, spoken: words(spoken), labels: words(labels), icons: words(icons), policy};
});
assert.ok(rows.length >= 150);
assert.equal(new Set(rows.map(r => r.surface + "/" + r.spoken[0])).size, rows.length);

// Each array entry is a distinct, visible and enabled control. A compound
// surface can expose more than one action family, e.g. search and posting.
function decide(request, controls) {
    const hits = [];
    for (const c of controls) {
        const relevant = rows.filter(r => r.surface === c.surface);
        const meanings = relevant.filter(r => c.label ? r.labels.includes(norm(c.label)) :
            c.icon && r.icons.includes(norm(c.icon)));
        if (!meanings.some(r => r.spoken.includes(norm(request)))) continue;
        if (meanings.length !== 1 || c.effect || meanings[0].policy === "must ask") return "ask";
        hits.push(c);
    }
    return hits.length === 1 ? "candidate" : "ask";
}
let cases = 0;
function expect(answer, request, ...buttons) {
    assert.equal(decide(request, buttons), answer, JSON.stringify({request, buttons}));
    cases++;
}
for (const row of rows) {
    const {surface, spoken, labels, icons, policy} = row;
    for (const request of spoken) {
        for (const [kind, values] of [["label", labels], ["icon", icons]]) {
            for (const value of values) {
                const button = {surface, [kind]: value};
                const shared = rows.some(r => r !== row && r.surface === surface &&
                    (kind === "label" ? r.labels : r.icons).includes(value));
                expect(policy === "must ask" || shared ? "ask" : "candidate", request, button);
                expect("ask", request, button, {...button});
            }
        }
        expect("ask", request, {surface, label: labels[0]}, {surface, icon: icons[0]});
    }
}
const play = {surface:"Player", label:"Play"};
expect("candidate", "  PLAY  this ", play);
expect("candidate", "pause it", {surface:"Player", icon:"two bars"});
expect("ask", "play this", play, {surface:"Player", label:"Resume"});
expect("ask", "play this", {...play, effect:"purchase"});
expect("ask", "play this", {surface:"Player", label:"Buy", icon:"triangle"});
expect("ask", "play this", {surface:"Player", label:"Playlist"});
expect("ask", "play this", {surface:"Unknown", label:"Play"});
expect("ask", "don't play this", play);
expect("ask", "go", {surface:"Social", label:"Post"}, {surface:"Results", label:"Search"});
expect("ask", "send it", {surface:"Form", icon:"right arrow"});
expect("ask", "send it", {surface:"Mail", label:"Send"});
expect("ask", "show password", {surface:"Account", icon:"eye"});
expect("ask", "delete file", {surface:"Files", icon:"trash"});
expect("ask", "buy now", {surface:"Shop", label:"Buy"});
console.log(rows.length + " meanings, " + new Set(rows.map(r => r.surface)).size + " surfaces, " + cases + " checks passed");
