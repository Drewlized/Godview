// Summarize reviewed trial outcomes without storing screen or audio contents.
const fs=require('fs'),assert=require('assert');
const ids=['tasks','visual','response','speech','interrupt','overlap','overlay','recovery'];
const timed=new Set(['response','interrupt']);
function summarize(trials){
  const groups=new Map(),seen=new Set();
  for(const t of trials){
    if(!ids.includes(t.id) || !Number.isInteger(t.trial) || t.trial<1 || typeof t.passed!=='boolean')
      throw Error('Invalid trial');
    const key=t.id+':'+t.trial;
    if(seen.has(key))throw Error('Duplicate trial '+key);
    seen.add(key);
    if(timed.has(t.id) && t.passed && (!Number.isFinite(t.elapsed_ms) || t.elapsed_ms<=0))
      throw Error('Successful timed trial needs elapsed_ms');
    if(!groups.has(t.id))groups.set(t.id,[]);
    groups.get(t.id).push(t);
  }
  return ids.filter(id=>groups.has(id)).map(id=>{
    const all=groups.get(id),passed=all.filter(t=>t.passed);
    const result={id,trials:all.length,passed:passed.length};
    if(timed.has(id)){
      const times=passed.map(t=>t.elapsed_ms).sort((a,b)=>a-b);
      result.p95_ms=times.length?times[Math.ceil(.95*times.length)-1]:null;
    }
    return result;
  });
}
if(process.argv[2]==='--self-test'){
  assert.deepStrictEqual(summarize([{id:'response',trial:1,passed:true,elapsed_ms:100},
    {id:'response',trial:2,passed:false}]),[{id:'response',trials:2,passed:1,p95_ms:100}]);
  assert.throws(()=>summarize([{id:'tasks',trial:1,passed:true},{id:'tasks',trial:1,passed:true}]));
  console.log('Trial summary self-tests passed');
}else{
  if(!process.argv[2])throw Error('Usage: node summarize-skydive-trials.cjs trials.jsonl');
  const trials=fs.readFileSync(process.argv[2],'utf8').split(/\r?\n/).filter(s=>s.trim()).map(s=>JSON.parse(s));
  console.log(JSON.stringify(summarize(trials),null,2));
}
