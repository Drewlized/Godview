// Generate the readable roadmap from the backlog and explicit verification evidence.
const fs=require('fs'), path=require('path'), assert=require('assert');
const root=path.resolve(__dirname,'..');
const read=f=>fs.readFileSync(path.join(root,f),'utf8');
const backlog=read('docs/BACKLOG.md');
const rows=[...backlog.matchAll(/^\| (P[0-2]-\d+) \| ([^|]+) \| (.+) \|\r?$/gm)]
  .map(m=>({id:m[1],title:m[2].trim(),acceptance:m[3].trim()}));
const evidence=JSON.parse(read('docs/roadmap-evidence.json'));
function validate(items,records){
  const ids=new Set(items.map(x=>x.id));
  if(ids.size!==items.length || ids.size===0)throw Error('Missing or duplicate backlog IDs');
  for(const [id,r] of Object.entries(records)){
    if(!ids.has(id))throw Error('Unknown evidence ID '+id);
    if(!['open','in-progress','verified'].includes(r.status))throw Error('Invalid status '+id);
    if(r.status==='verified'){
      if(r.scope!=='integrated' || !/^[a-f0-9]{40}$/.test(r.revision||'') ||
         !Array.isArray(r.checks) || !r.checks.length || r.checks.some(x=>typeof x!=='string'||!x.trim()) ||
         !r.result || !r.limitations || !r.evidence || !fs.existsSync(path.resolve(root,r.evidence.split('#')[0])))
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
    if(e.evidence)output+=' · [Evidence](../'+e.evidence+')';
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
  console.log('Roadmap validation self-tests passed');
}else{
  fs.writeFileSync(target,output);
  console.log('Wrote roadmap for '+rows.length+' items');
}
