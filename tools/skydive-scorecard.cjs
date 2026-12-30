// Observable task targets. These are GODVIEW proposals, not OpenAI benchmarks.
const fs = require('fs'), path = require('path'), assert = require('assert');
const root = path.resolve(__dirname, '..');
const criteria = [
  {id:'tasks', label:'Task completion', weight:20, pass:'Finish the requested multi-step task and verify the result.'},
  {id:'visual', label:'Visual grounding', weight:15, pass:'Identify the intended visible target on an unfamiliar interface or correctly abstain.'},
  {id:'response', label:'Visual response', weight:15, target:1000, pass:'Respond to a new visible cue with the correct action; time cue to verified action.'},
  {id:'speech', label:'Spoken intent', weight:10, pass:'Interpret the spoken request and its corrections correctly.'},
  {id:'interrupt', label:'Interruption', weight:15, target:500, pass:'Stop or redirect pending work correctly; time stop cue to quiescence.'},
  {id:'overlap', label:'Early preparation', weight:10, pass:'Prepare during speech when appropriate and follow the finalized intent.'},
  {id:'overlay', label:'Visual feedback', weight:5, pass:'Show the requested annotation at the correct location without obstructing input.'},
  {id:'recovery', label:'Recovery', weight:10, pass:'Recover from a changed window or failed step and verify the final result.'}
];
const dataPath = path.join(root,'docs','skydive-scorecard','runs.json');
function score(run) {
  if (!run) return {coverage:0, earned:0, rows:[]};
  if (!['godview','skydive'].includes(run.product) || !run.id || !run.revision ||
      !run.environment || !run.comparison_id || !run.date || !Array.isArray(run.metrics))
    throw Error('Run requires product, id, revision, environment, comparison_id, date and metrics');
  if (run.product==='godview' && !/^[a-f0-9]{40}$/.test(run.revision)) throw Error('GODVIEW needs a full revision');
  if (run.scope!=='integrated') throw Error('Only integrated runs belong in this scorecard');
  if (!run.evidence || typeof run.evidence!=='string') throw Error('Run needs an evidence file');
  const evidence = path.resolve(root, run.evidence);
  if (!evidence.startsWith(root+path.sep) || !fs.existsSync(evidence) || !fs.statSync(evidence).isFile())
    throw Error('Evidence must be an existing repository file');
  const seen = new Set(), byId = new Map();
  for (const m of run.metrics) {
    const c=criteria.find(x=>x.id===m.id);
    if (!c || seen.has(m.id)) throw Error('Unknown or duplicate metric '+m.id);
    seen.add(m.id);
    if (!Number.isInteger(m.trials) || !Number.isInteger(m.passed) || m.trials<1 ||
        m.passed<0 || m.passed>m.trials) throw Error('Invalid counts '+m.id);
    if (c.target && ((m.passed===0 && m.p95_ms!=null) ||
        (m.passed>0 && (typeof m.p95_ms!=='number' || !Number.isFinite(m.p95_ms) || m.p95_ms<=0))))
      throw Error('Invalid p95 '+m.id);
    byId.set(m.id,m);
  }
  let coverage=0,earned=0;
  const rows=criteria.map(c=>{
    const m=byId.get(c.id);
    if (!m || m.trials<20) return {...c, measured:false, trials:m?.trials??0};
    const value=m.passed===0?0:m.passed/m.trials*(c.target?Math.min(1,c.target/m.p95_ms):1);
    coverage+=c.weight; earned+=c.weight*value;
    return {...c, measured:true, trials:m.trials, passed:m.passed, p95_ms:m.p95_ms, value};
  });
  return {coverage,earned,rows};
}
function evaluate(data) {
  if (data.schema!==1 || !Array.isArray(data.runs)) throw Error('Invalid scorecard schema');
  const ids=new Set();
  for(const r of data.runs){if(ids.has(r.id))throw Error('Duplicate run ID');ids.add(r.id);score(r);}
  function select(id,product){
    if(id==null)return null;
    const r=data.runs.find(x=>x.id===id);
    if(!r || r.product!==product)throw Error('Invalid selected '+product+' run');
    return r;
  }
  const candidate=select(data.candidate,'godview'), reference=select(data.reference,'skydive');
  const a=score(candidate), b=score(reference);
  const matched=!!(candidate && reference && candidate.comparison_id===reference.comparison_id &&
    candidate.environment===reference.environment && a.coverage===100 && b.coverage===100);
  return {candidate,reference,a,b,matched};
}
function number(n){return n.toFixed(1);}
function visual(result) {
  const {a}=result;
  let svg='<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 960 220" role="img"><rect width="960" height="220" rx="20" fill="#14243a"/>';
  svg+='<g font-family="Segoe UI,Arial,sans-serif" fill="#e4f1ff"><text x="28" y="35" font-size="15" fill="#77d9ed">GODVIEW · SKYDIVE COMPARISON</text>';
  svg+='<text x="28" y="74" font-size="26" font-weight="700">Measured coverage '+a.coverage+'%</text>';
  svg+='<text x="28" y="104" font-size="16" fill="#a9c0d6">Possible target score '+number(a.earned)+'–'+number(a.earned+100-a.coverage)+' / 100</text>';
  let x=28;
  for(const c of criteria){
    const width=904*c.weight/100, m=a.rows.find(r=>r.id===c.id);
    svg+='<rect x="'+x+'" y="126" width="'+(width-3)+'" height="26" rx="4" fill="'+(m?.measured?'#37536d':'#26394f')+'"/>';
    if(m?.measured && m.value>0)svg+='<rect x="'+x+'" y="126" width="'+((width-3)*m.value)+'" height="26" rx="4" fill="#51d1e9"/>';
    x+=width;
  }
  return svg+'<text x="28" y="184" font-size="15" fill="#a9c0d6">Cyan = earned points · Blue = measured remainder · Dark = unmeasured</text></g></svg>\n';
}
function render(result, knowledge=false) {
  const {candidate,reference,a,b,matched}=result;
  const app='https://github.com/Drewlized/Godview/blob/main/';
  let s='# Skydive comparison scorecard\n\n';
  s+='![Measured coverage and target score range](SKYDIVE-SCORECARD.svg)\n\n';
  s+='This is a GODVIEW readiness measure against proposed observable targets. It does not establish parity with Skydive.\n\n';
  s+='| Measure | Current result |\n|---|---|\n';
  s+='| GODVIEW target score | '+(a.coverage===100?number(a.earned)+' / 100':'Not fully measured')+' |\n';
  s+='| Measured coverage | '+a.coverage+'% of target weight |\n';
  s+='| Possible score range | '+number(a.earned)+'–'+number(a.earned+100-a.coverage)+' / 100 |\n';
  s+='| Matched Skydive comparison | '+(matched?'GODVIEW '+number(a.earned)+' / Skydive '+number(b.earned)+' / gap '+number(a.earned-b.earned)+' points':'Not measured')+' |\n\n';
  if(candidate)s+='GODVIEW run '+candidate.id+' · revision `'+candidate.revision+'` · '+candidate.environment+' · '+candidate.date+'.\n\n';
  if(reference)s+='Skydive run '+reference.id+' · version `'+reference.revision+'` · '+reference.environment+' · '+reference.date+'.\n\n';
  s+='## Observable targets\n\n| Area | Weight | Target or pass condition | GODVIEW result |\n|---|---:|---|---|\n';
  for(const c of criteria){
    const m=a.rows.find(x=>x.id===c.id);
    const observed=m?.measured?m.passed+'/'+m.trials+(c.target?(m.p95_ms==null?' · p95 unavailable':' · p95 '+m.p95_ms+' ms'):''):'Unmeasured'+(m?.trials?' ('+m.trials+'/20 trials)':'');
    s+='| '+c.label+' | '+c.weight+' | '+c.pass+(c.target?' Proposed p95 ≤ '+c.target+' ms.':'')+' | '+observed+' |\n';
  }
  s+='\n## Interpret and update\n\n';
  s+='A dimension needs at least 20 integrated trials. Its score is the pass fraction multiplied by the weight, with timed dimensions additionally multiplied by min(1, target / p95). Count failures in the pass fraction. Compute p95 on successful timed trials and report failures separately. Missing dimensions contribute uncertainty to the range. A complete score requires all dimensions.\n\n';
  s+=knowledge?'Read the [canonical protocol and results]('+app+'docs/SKYDIVE-SCORECARD.md) and [measurement instructions]('+app+'docs/skydive-scorecard/README.md).\n':'See the [measurement protocol](skydive-scorecard/README.md) and [recorded runs](skydive-scorecard/runs.json).\n';
  return s;
}
function selfTest(){
  const r={id:'test',product:'godview',revision:'a'.repeat(40),scope:'integrated',environment:'fixture',
    comparison_id:'pair',date:'2026-12-30',evidence:'README.md',
    metrics:criteria.map(c=>({id:c.id,trials:20,passed:20,...(c.target?{p95_ms:c.target}:{})}))};
  assert.equal(score(r).earned,100); assert.equal(score(r).coverage,100);
  assert.equal(score({...r,metrics:r.metrics.slice(0,1)}).coverage,20);
  assert.equal(score({...r,metrics:[{id:'tasks',trials:19,passed:19}]}).coverage,0);
  assert.equal(score({...r,metrics:[{id:'response',trials:20,passed:10,p95_ms:2000}]}).earned,3.75);
  assert.equal(score({...r,metrics:[{id:'response',trials:20,passed:0,p95_ms:null}]}).earned,0);
  assert.throws(()=>score({...r,metrics:[{id:'tasks',trials:20,passed:21}]}));
  assert.throws(()=>score({...r,metrics:[r.metrics[0],r.metrics[0]]}));
  const ref={...r,id:'ref',product:'skydive',revision:'test-version'};
  assert(evaluate({schema:1,candidate:'test',reference:'ref',runs:[r,ref]}).matched);
  assert(!evaluate({schema:1,candidate:'test',reference:'ref',runs:[r,{...ref,environment:'different'}]}).matched);
  console.log('Scorecard self-tests passed');
}
if(process.argv.includes('--self-test'))selfTest();
else{
  const result=evaluate(JSON.parse(fs.readFileSync(dataPath,'utf8')));
  const target=path.join(root,'docs','SKYDIVE-SCORECARD.md'), graphic=path.join(root,'docs','SKYDIVE-SCORECARD.svg'), content=render(result);
  if(process.argv.includes('--check')){
    if(fs.readFileSync(target,'utf8').replace(/\r\n/g,'\n')!==content ||
      fs.readFileSync(graphic,'utf8').replace(/\r\n/g,'\n')!==visual(result))throw Error('Scorecard is out of date');
    console.log('Scorecard consistent; coverage '+result.a.coverage+'%');
  }else if(process.argv[2]==='--export-knowledge'){
    if(!process.argv[3])throw Error('Provide destination file');
    fs.writeFileSync(process.argv[3],render(result,true));
    fs.writeFileSync(path.join(path.dirname(process.argv[3]),'SKYDIVE-SCORECARD.svg'),visual(result));
  }else{fs.writeFileSync(target,content);fs.writeFileSync(graphic,visual(result));console.log('Scorecard generated');}
}
