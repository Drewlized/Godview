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

const controls=new Set(["stop","wait stop","cancel that","mute","unmute",
  "actually make it the fourth one","hold on I meant the last one"]);
const controlRow=r=>["command","babble"].includes(r.Kind) && controls.has(r.Expected);
function scoreControls(model,rows,baseline,paired){
  const groups=new Map();
  for(const [i,row] of rows.entries()){
    const {Expected:ref,Heard:live,Control:c}=row;
    if(!controlRow(row)){
      assert(c===undefined,"Unexpected control at "+i);
      continue;
    }
    if(!groups.has(ref))groups.set(ref,{model,ref,n:0,liveExact:0,empty:0,opposite:0,
      offsets:[],final:paired?{exact:0,empty:0,bothWrong:0,opposite:0}:null});
    const g=groups.get(ref);
    const opposite=s=>(ref==="mute" && exact(s,"unmute")) || (ref==="unmute" && exact(s,"mute"));
    g.n++;
    if(!live.trim())g.empty++;
    if(opposite(live))g.opposite++;
    if(exact(ref,live)){
      g.liveExact++;
      assert(Number.isFinite(row.Lag),"Missing last change time at "+i);
      g.offsets.push(row.Lag);
    }
    if(!paired)continue;
    assert(c && c.ClipIndex===i && typeof c.Heard==="string" && c.Exact===exact(ref,c.Heard),
      "Missing or inconsistent control at "+i);
    assert(c.Heard===baseline[i].Control.Heard,"Final controls disagree at "+i);
    if(c.Exact)g.final.exact++;
    else if(!exact(ref,live))g.final.bothWrong++;
    if(!c.Heard.trim())g.final.empty++;
    if(opposite(c.Heard))g.final.opposite++;
  }
  return Array.from(groups.values(),({offsets,...g})=>{
    offsets.sort((a,b)=>a-b);
    const rank=p=>offsets.length?offsets[Math.ceil(p*offsets.length)-1]:null;
    return {...g,exactLastChangeMsFromEnd:{p50:rank(.5),p95:rank(.95)}};
  });
}

// Emit replay inputs only for paired synthetic interruption prompts. The final
// reading may differ from the reference but still mean stop. Application tests
// decide whether it actually cancels, without treating a text match as success.
function blankInterruptions(data){
  return Object.entries(data).flatMap(([model,rows])=>rows.flatMap((r,index)=>{
    if(!controlRow(r) || !["stop","wait stop","cancel that"].includes(r.Expected) || r.Heard.trim())return [];
    return [{model,index,kind:r.Kind,ref:r.Expected,samples:r.Audio===undefined?null:Math.round(r.Audio*16000),
      final:r.Control.Heard,exact:r.Control.Exact}];
  }));
}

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
      // Neighboring clips can share both reference and kind. The two decoders
      // must also have been fed the same duration when the artifact supplies it.
      if(row.Audio!==undefined || original.Audio!==undefined)
        assert(Number.isFinite(row.Audio) && row.Audio>0 && row.Audio===original.Audio,"Different clip duration at "+i);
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
  // Old artifacts contain zero control pairs. Reject partial coverage instead of
  // counting missing decodes as empty strings or excluding the hardest clips.
  const paired=Object.values(data).some(rows=>rows.some(r=>r.Control!==undefined));
  const controlScores=Object.entries(data).flatMap(([model,rows])=>scoreControls(model,rows,baseline,paired));
  return {counts,sharedSyntheticLosses:legacy?null:losses,controlScores,blankInterruptions:paired?blankInterruptions(data):null};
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
  const u={Kind:"command",Expected:"unmute",Heard:"MUTE",Lag:12};
  const stop={Kind:"babble",Expected:"stop",Heard:"",Lag:-900};
  const first=inspect({current:[recorded,u,stop]}).controlScores;
  assert(first[0].opposite===1 && first[0].final===null && first[1].empty===1 && first[1].exactLastChangeMsFromEnd.p95===null);
  const full=[recorded,{...u,Control:{ClipIndex:1,Heard:"Unmute.",Exact:true}},
    {...stop,Control:{ClipIndex:2,Heard:"",Exact:false}},
    {...stop,Heard:"Stop.",Lag:-13,Control:{ClipIndex:3,Heard:"stop",Exact:true}}];
  const scores=inspect({current:full}).controlScores;
  assert(scores[0].final.exact===1 && scores[0].final.bothWrong===0);
  assert(scores[1].final.empty===1 && scores[1].final.bothWrong===1 && scores[1].exactLastChangeMsFromEnd.p50===-13);
  assert.throws(()=>inspect({current:[...full,u]}),/inconsistent control/);
  assert.throws(()=>inspect({current:full,second:[...full.slice(0,3),
    {...full[3],Control:{ClipIndex:3,Heard:"",Exact:false}}]}),/disagree/);
  assert.throws(()=>inspect({current:[recorded,full[2]]}),/inconsistent control/);
  assert.equal(inspect({current:[recorded,u,stop]}).blankInterruptions,null);
  const silent={...stop,Audio:.6141875,Heard:"  ",Control:{ClipIndex:2,Heard:"Stop it.",Exact:false}};
  const other=[recorded,full[1],silent,full[3]];
  assert.deepEqual(inspect({current:other}).blankInterruptions,
    [{model:"current",index:2,kind:"babble",ref:"stop",samples:9827,final:"Stop it.",exact:false}]);
  for(const Audio of [undefined,null,-1,.52,Infinity])
    assert.throws(()=>inspect({current:other,second:[recorded,full[1],{...silent,Audio},full[3]]}),/duration/);
  console.log("Paired speech checks passed");
}else{
  const data=JSON.parse(fs.readFileSync(process.argv[2],"utf8"));
  console.log(JSON.stringify(inspect(data,process.argv[3]==="--legacy"),null,2));
}
