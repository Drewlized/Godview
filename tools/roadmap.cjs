// Generate the readable roadmap from the backlog and explicit verification evidence.
const fs=require('fs'), path=require('path'), assert=require('assert');
const root=path.resolve(__dirname,'..');
const read=f=>fs.readFileSync(path.join(root,f),'utf8');
const backlog=read('docs/BACKLOG.md');
const rows=[...backlog.matchAll(/^\| (P[0-2]-\d+) \| ([^|]+) \| (.+) \|\r?$/gm)]
  .map(m=>({id:m[1],title:m[2].trim(),acceptance:m[3].trim()}));
const evidence=JSON.parse(read('docs/roadmap-evidence.json'));
function evidenceLinks(record){
  const latest=record.additionalEvidence?.findLast(entry=>entry.evidence)?.evidence;
  return [...new Set([record.evidence,latest].filter(Boolean))];
}
// The evidence records use plain ATX headings. Mirror GitHub section links
// for those headings, ignoring examples inside backtick and tilde fences.
function sections(markdown){
  const found=new Set();
  let fence;
  for(const line of markdown.split(/\r?\n/)){
    const marker=/^ {0,3}(`{3,}|~{3,})(.*)$/.exec(line);
    if(fence){
      if(marker && marker[1][0]===fence[0] && marker[1].length>=fence.length && !marker[2].trim())fence=null;
      continue;
    }
    if(marker){fence=marker[1];continue;}
    const heading=/^ {0,3}#{1,6}[ \t]+(.+)$/.exec(line);
    if(!heading)continue;
    const base=heading[1].replace(/[ \t]+#+[ \t]*$/,'').trim().toLowerCase()
      .replace(/[^\p{L}\p{M}\p{N}_ -]/gu,'').replace(/ /g,'-');
    let anchor=base;
    for(let n=1;found.has(anchor);n++)anchor=base+'-'+n;
    found.add(anchor);
  }
  return found;
}
function validate(items,records){
  const headings=new Map();
  const ids=new Set(items.map(x=>x.id));
  if(ids.size!==items.length || ids.size===0)throw Error('Missing or duplicate backlog IDs');
  for(const [id,r] of Object.entries(records)){
    if(!ids.has(id))throw Error('Unknown evidence ID '+id);
    if(!['open','in-progress','verified'].includes(r.status))throw Error('Invalid status '+id);
    if(r.additionalEvidence!==undefined && !Array.isArray(r.additionalEvidence))
      throw Error('Invalid additional evidence list for '+id);
    for(const entry of [r,...(r.additionalEvidence||[])]){
      // Some legacy measurements are self-contained. Check every supplied file link.
      if(entry.evidence===undefined)continue;
      const ref=entry.evidence;
      if(typeof ref!=='string' || !ref || /[()\\\s]/.test(ref))throw Error('Invalid evidence link for '+id);
      const [relative,anchor]=ref.split('#');
      const file=path.resolve(root,relative);
      if(!file.startsWith(root+path.sep) || !fs.statSync(file,{throwIfNoEntry:false})?.isFile())
        throw Error('Missing repository evidence file for '+id+': '+ref);
      if(anchor!==undefined){
        if(!/\.md$/i.test(relative) || !anchor || ref!==relative+'#'+anchor)
          throw Error('Invalid evidence section for '+id+': '+ref);
        if(!headings.has(file))headings.set(file,sections(fs.readFileSync(file,'utf8')));
        if(!headings.get(file).has(anchor))throw Error('Missing evidence section for '+id+': '+ref);
      }
    }
    if(r.status==='verified'){
      if(r.scope!=='integrated' || !/^[a-f0-9]{40}$/.test(r.revision||'') ||
         !Array.isArray(r.checks) || !r.checks.length || r.checks.some(x=>typeof x!=='string'||!x.trim()) ||
         !r.result || !r.limitations || !r.evidence)
        throw Error('Verified item requires integrated scope, revision, checks, result, limitations and an existing evidence file: '+id);
    }
  }
}
validate(rows,evidence);
const states={open:'Open','in-progress':'In progress',verified:'Verified'};
let output='# Godview roadmap\n\n[Acceptance criteria](BACKLOG.md) · [Existing results](STATUS.md) · [Evidence records](roadmap-evidence.json)\n\n';
output+='Check this page before work. Update the evidence record after verification and regenerate with `node tools/roadmap.cjs`. A checked item requires evidence of the full integrated acceptance criteria. Partial and fixture results stay open or in progress.\n\n';
for(const priority of ['P0','P1','P2']){
  const group=rows.filter(r=>r.id.startsWith(priority+'-'));
  output+='## '+priority+'\n\n';
  for(const r of group){
    const e=evidence[r.id]||{status:'open'};
    output+='- ['+(e.status==='verified'?'x':' ')+'] **'+r.id+' · '+r.title+'** — '+states[e.status];
    const [primary,latest]=evidenceLinks(e);
    if(primary)output+=' · [Evidence](../'+primary+')';
    if(latest)output+=' · [Latest record](../'+latest+')';
    output+='\n';
  }
  output+='\n';
}
output=output.trimEnd()+'\n';
const target=path.join(root,'docs/ROADMAP.md');
if(process.argv.includes('--check')){
  if(!fs.existsSync(target) || fs.readFileSync(target,'utf8').replace(/\r\n/g,'\n')!==output)
    throw Error('Roadmap is out of date. Run node tools/roadmap.cjs');
  console.log('Roadmap consistent: '+rows.length+' items, '+Object.values(evidence).filter(x=>x.status==='verified').length+' verified');
}else if(process.argv.includes('--self-test')){
  const test=[{id:'P0-01'}];
  assert.throws(()=>validate(test,{'P0-01':{status:'verified',scope:'fixture'}}));
  assert.throws(()=>validate(test,{'P0-02':{status:'open'}}));
  assert.throws(()=>validate([...test,...test],{}));
  validate(test,{'P0-01':{status:'in-progress'}});
  const record={status:'in-progress',evidence:'docs/BACKLOG.md',additionalEvidence:[{evidence:'docs/GOAL.md#priority'},{result:'inline'}]};
  assert.deepStrictEqual(evidenceLinks(record),['docs/BACKLOG.md','docs/GOAL.md#priority']);
  assert.deepStrictEqual(evidenceLinks({...record,evidence:'docs/GOAL.md#priority'}),['docs/GOAL.md#priority']);
  validate(test,{'P0-01':{...record,additionalEvidence:[{evidence:'docs/BACKLOG.md#verify-and-record'}]}});
  const sample=['## Start Here!','````md','## Example','```','## Still fenced','````',
    '  ~~~','## Also fenced','  ~~~','### Start Here! ###','## Start Here-1','    ## Indented','## Q&A'];
  assert.deepStrictEqual([...sections(sample.join('\r\n'))],['start-here','start-here-1','start-here-1-1','qa']);
  assert.throws(()=>validate(test,{'P0-01':{status:'open',evidence:'docs/BACKLOG.md#renamed-heading'}}),/Missing evidence section/);
  for(const evidence of ['docs/does-not-exist.md','../outside.md','docs','',false,
      'docs/BACKLOG.md#','docs/BACKLOG.md#missing','docs/BACKLOG.md#verify-and-record#extra','tools/roadmap.cjs#section'])
    assert.throws(()=>validate(test,{'P0-01':{...record,additionalEvidence:[{evidence}]}}),/evidence/);
  console.log('Roadmap validation self-tests passed');
}else{
  fs.writeFileSync(target,output);
  console.log('Wrote roadmap for '+rows.length+' items');
}
