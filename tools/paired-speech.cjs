// Inspect stream-compare.json offline. Never send the stored text to the assistant.
const assert = require("node:assert/strict");
const fs = require("node:fs");

// Keep in step with Words in tests/stream-compare/Program.cs.
const words = s => (s.toLowerCase().replaceAll("’","'").replaceAll("don't","do not")
  .replaceAll("you tube","youtube").replaceAll("note pad","notepad").replaceAll("ok ","okay ")
  .replace(/\bmr\.?(?= )/g,"mister").replace(/\bmrs\.?(?= )/g,"missus")
  .match(/[a-z0-9']+/g) || []).map(x=>x.replace(/^'+|'+$/g,"")).filter(Boolean);
const marked = s => words(s).some(x=>["no","not","never"].includes(x));
const exact = (a,b,sep=" ") => words(a).join(sep)===words(b).join(sep);
const prompts = new Map([
  ["no the blue button","correction"],
  ...["don't close this tab","do not click send","do not unmute","never delete that file"].map(x=>[x,"prohibition"])
]);

function inspect(data,legacy=false){
  const baseline=data.current;
  assert(Array.isArray(baseline) && baseline.length, "Missing current model");
  const counts=[], losses=[];
  for(const [model,rows] of Object.entries(data)){
    assert(Array.isArray(rows) && rows.length===baseline.length, "Unmatched corpus length");
    const byKind=new Map();
    for(const [i,row] of rows.entries()){
      const {Expected:ref,Heard:live,Kind:kind,Paired:pair}=row;
      const original=baseline[i];
      assert(ref===original.Expected && kind===original.Kind, "Different clip order at "+i);
      if(!byKind.has(kind))byKind.set(kind,{model,kind,clips:0,joined:0,exact:0,marked:0,liveLost:0});
      const score=byKind.get(kind);
      score.clips++;
      if(exact(ref,live,""))score.joined++;
      if(exact(ref,live))score.exact++;
      if(!marked(ref)){
        assert(!pair,"Unexpected paired reference at "+i);
        continue;
      }
      score.marked++;
      if(!marked(live))score.liveLost++;
      if(legacy)continue;
      assert(pair && pair.ClipIndex===i && typeof pair.Heard==="string", "Missing or misplaced pair at "+i);
      assert(pair.Heard===original.Paired.Heard, "Final readings disagree at "+i);
      assert(pair.LiveLost===!marked(live) && pair.FinalLost===!marked(pair.Heard) &&
        pair.Exact===exact(ref,pair.Heard), "Inconsistent pair at "+i);
      if(pair.LiveLost && pair.FinalLost && (kind==="command" || kind==="babble"))
        losses.push({model,index:i,kind,intent:prompts.get(ref)??"unclassified",ref,live,final:pair.Heard});
    }
    counts.push(...byKind.values());
  }
  assert(counts.some(x=>x.marked>0),"No marked references");
  return {counts,sharedSyntheticLosses:legacy?null:losses};
}

if(process.argv[2]==="--self-test"){
  const row={Kind:"command",Expected:"do not click send",Heard:"do not clicks end"};
  const missing={...row,Heard:"click send"};
  const pair={ClipIndex:0,Heard:"",LiveLost:true,FinalLost:true,Exact:false};
  const recorded={...missing,Paired:pair};
  const old=inspect({current:[row]},true);
  assert(old.counts[0].joined===1 && old.counts[0].exact===0 && old.sharedSyntheticLosses===null);
  assert.throws(()=>inspect({current:[missing]}),/Missing/);
  const correction={...recorded,Expected:"no the blue button",Heard:"know the blue button",Paired:{...pair,ClipIndex:1}};
  const replay=inspect({current:[recorded,correction]}).sharedSyntheticLosses;
  assert.deepEqual(replay.map(r=>[r.index,r.intent,r.final]),[[0,"prohibition",""],[1,"correction",""]]);
  assert.throws(()=>inspect({current:[recorded,recorded]}),/misplaced/);
  assert.throws(()=>inspect({current:[recorded],other:[{...recorded,Paired:{...pair,Heard:"click"}}]}),/disagree/);
  assert.throws(()=>inspect({current:[{...recorded,Paired:{...pair,FinalLost:false}}]}),/Inconsistent/);
  console.log("Paired speech checks passed");
}else{
  const data=JSON.parse(fs.readFileSync(process.argv[2],"utf8"));
  console.log(JSON.stringify(inspect(data,process.argv[3]==="--legacy"),null,2));
}
