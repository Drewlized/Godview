"use strict";
// Shadow replay: proposals are not actual runtime completions.
function evaluate(trace,mode){
  const polls=trace.polls.slice().sort((a,b)=>a.t-b.t),events=trace.events.slice().sort((a,b)=>a.t-b.t);
  let last=trace.initial,changedAt=null,stable=0,size=trace.initialSize??null,next=0,count=0,eventIndex=0,at=null,acceptedPosition=null,invalid=false,skipped=0;
  const valid=p=>p.valid&&Number.isFinite(p.pos)&&Number.isFinite(p.size)&&p.pos>=0&&p.pos<=100&&p.size>=0&&p.size<=100&&(size===null||p.size===size)&&(p.pos-trace.initial)*trace.direction>=0;
  // First pass: policy sees only its scheduled samples. It cannot magically
  // see an invalid observation made by a separate, denser recorder.
  for(const p of polls){
    if(p.t<0||p.t>1200)continue;
    let wake=false;
    while(eventIndex<events.length&&events[eventIndex].t<=p.t){
      const e=events[eventIndex++];if(e.t>=0&&Number.isFinite(e.value))wake=true;
    }
    if(p.t<next&&!(mode==="event"&&wake)){skipped++;continue;}
    count++;
    if(!valid(p)){invalid=true;break;}
    size=p.size;
    if(p.pos!==last){changedAt=p.t;stable=0;last=p.pos;}else stable++;
    const moved=(p.pos-trace.initial)*trace.direction>0,quiet=changedAt!==null?p.t-changedAt:0;
    const ok=mode==="fixed"?p.t>=660&&count>=23&&stable>=4:
      mode==="adaptive"||mode==="event"?p.t>=660&&quiet>=120&&stable>=4:
      mode==="progress"?quiet>=180&&stable>=3:
      trace.providerComplete!=null&&p.t>=trace.providerComplete&&quiet>=90&&stable>=2;
    if(moved&&ok){at=p.t;acceptedPosition=p.pos;break;}
    next=p.t+((mode==="adaptive"||mode==="event")?(moved&&quiet>=90?60:30):30);
  }
  // Second pass is an independent retrospective safety audit, not an
  // implementable online guard. Include observations skipped by policy.
  const horizon=trace.observationEnd??polls.at(-1)?.t??0;
  const relevant=polls.filter(p=>p.t>=0&&p.t<=horizon);
  const initialRange=trace.initialSize??relevant[0]?.size;
  const bad=p=>!p.valid||!Number.isFinite(p.pos)||!Number.isFinite(p.size)||p.pos<0||p.pos>100||p.size<0||p.size>100||p.size!==initialRange||(p.pos-trace.initial)*trace.direction<0;
  const invalidBefore=at!==null&&relevant.some(p=>p.t<=at&&bad(p));
  const invalidAfter=at!==null&&relevant.some(p=>p.t>at&&bad(p));
  const resumed=at!==null&&relevant.some(p=>p.t>at&&p.pos!==acceptedPosition);
  const lower=trace.browserEndLower??null,upper=trace.browserEndUpper??null;
  const completion=at===null?"none":lower!==null&&at<lower?"definitely-before-bracket":upper!==null&&at>=upper?"after-bracket":lower!==null&&upper!==null?"clock-uncertain":trace.synthetic&&trace.oracle!=null?(at<trace.oracle?"before-synthetic-completion":"after-synthetic-completion"):"unknown";
  const early=at===null?null:trace.synthetic&&trace.oracle!=null?at<trace.oracle:lower!==null&&at<lower?true:upper!==null&&at>=upper?false:null;
  const auditNoContradiction=at!==null&&!invalidBefore&&!invalidAfter&&!resumed&&early!==true;
  const auditedSafe=auditNoContradiction&&early===false;
  return {at,polls:count,skipped,early,invalid,invalidBefore,invalidAfter,resumed,completion,auditNoContradiction,auditedSafe,receiptWarning:at!==null&&trace.oracle!=null?at<trace.oracle:null};
}
function synthetic(name,moves,oracle,options={}){
  const polls=[];let pos=options.initial??0;
  for(let t=0;t<=1800;t+=30){for(const [at,value] of moves)if(at===t)pos=value;
    polls.push({t,pos,size:options.rangeAt!=null&&t>=options.rangeAt?20:10,valid:(options.invalidAt==null||t<options.invalidAt)&&!(options.transient??[]).includes(t)});}
  return {synthetic:true,name,initial:options.initial??0,initialSize:10,direction:options.direction??1,polls,events:options.events??[],oracle,providerComplete:options.providerComplete,observationEnd:1800};
}
function selfTest(log){
  const cases=[
    synthetic("ordinary",[[150,5],[300,10]],330,{events:[{t:150,value:5},{t:300,value:10}],providerComplete:330}),
    synthetic("delayed",[[390,10]],420),
    synthetic("inertia-pause",[[120,5],[570,10]],600,{events:[{t:120,value:5}]}),
    synthetic("multiple-pauses",[[90,2],[420,5],[900,10]],930),
    synthetic("late-snap",[[120,5],[1050,10]],1080),
    synthetic("duplicate-stale-out-of-order",[[300,10]],330,{events:[{t:30,value:90},{t:-30,value:90},{t:0,value:0},{t:30,value:90},{t:450,value:1}]}),
    synthetic("missing",[[180,10]],210),
    synthetic("late-notification",[[180,10]],210,{events:[{t:800,value:10}]}),
    synthetic("boundary",[],null,{events:[{t:60,value:10}]}),
    synthetic("navigation",[[120,5]],null,{invalidAt:150}),
    synthetic("range-change",[[120,5]],null,{rangeAt:150}),
    synthetic("infinite-feed-range-change",[[120,5],[450,10]],null,{rangeAt:450}),
    synthetic("cancel-before",[],null,{invalidAt:0}),
    synthetic("cancel-after",[[120,5]],null,{invalidAt:150}),
    synthetic("takeover-after-proposal",[[120,5]],null,{invalidAt:900}),
    synthetic("transient-invalid-skipped",[[90,5],[300,10]],330,{transient:[210]}),
    synthetic("wrong-direction",[[120,0]],null,{initial:10,direction:1}),
    synthetic("nested-wrong-pane",[[120,5]],null,{invalidAt:150}),
    synthetic("horizontal-reverse",[[150,5],[300,0]],330,{initial:10,direction:-1,providerComplete:330}),
    synthetic("virtualized-range-change",[[120,5],[450,10]],null,{rangeAt:450})
  ];
  let rejected=0,unsafeProposals=0;
  for(const c of cases)for(const m of ["fixed","adaptive","event","progress","provider"]){
    const r=evaluate(c,m);
    const unsafe=["boundary","navigation","range-change","infinite-feed-range-change","cancel-before","cancel-after","takeover-after-proposal","transient-invalid-skipped","wrong-direction","nested-wrong-pane","virtualized-range-change"].includes(c.name);
    if(unsafe&&r.auditedSafe)throw Error(c.name+" audited safe by "+m);
    if(["boundary","navigation","range-change","cancel-before","cancel-after","wrong-direction","nested-wrong-pane"].includes(c.name)&&r.at!==null)throw Error(c.name+" accepted by "+m);
    if(["ordinary","delayed","missing","late-notification","duplicate-stale-out-of-order","horizontal-reverse"].includes(c.name)&&m!=="provider"&&(r.at===null||!r.auditedSafe))throw Error(c.name+" failed valid completion "+m);
    if(c.name==="inertia-pause"&&m==="progress"&&(!r.early||!r.resumed))throw Error("Expected premature progress-only proposal");
    if(c.name==="late-snap"&&m==="fixed"&&!r.resumed)throw Error("Missed post-proposal snap");
    if(c.name==="transient-invalid-skipped"&&m==="adaptive"&&!(r.at!==null&&r.invalidBefore))throw Error("Skipped transient invalid observation not reproduced");
    if(m==="provider"&&c.providerComplete==null&&r.at!==null)throw Error("Fabricated provider completion");
    if(m==="provider"&&c.providerComplete!=null&&!r.auditedSafe)throw Error("Expected provider completion");
    if(r.at===null)rejected++;else if(!r.auditedSafe)unsafeProposals++;
    log("REPLAY_SYNTHETIC "+JSON.stringify({scenario:c.name,mode:m,...r}));
  }
  return {combinations:cases.length*5,rejected,unsafeProposals};
}
console.log("REPLAY_ASSERTIONS "+JSON.stringify(selfTest(console.log)));
const fs=require("node:fs");
for(const file of process.argv.slice(2)){
 const raw=fs.readFileSync(file), data=raw[0]===255&&raw[1]===254?raw.toString("utf16le"):raw.toString("utf8");
 let n=0;for(const line of data.split(/\r?\n/)){const at=line.indexOf("SETTLE_TRACE ");if(at<0)continue;const trace=JSON.parse(line.slice(at+13));n++;
 if(trace.schema!==2||!(trace.requestEntry<=trace.methodEntry&&trace.methodEntry<=trace.dispatchBegin&&trace.dispatchBegin<=0&&0<=trace.returned&&trace.returned<=trace.verificationComplete&&trace.verificationComplete<=trace.observationEnd)||trace.armSent>trace.armAck||trace.browserEndLower>trace.browserEndUpper)throw Error("Invalid timing schema/order");
 for(const mode of ["fixed","adaptive","event","progress","provider"]){const result=evaluate(trace,mode);console.log("REPLAY_REAL "+JSON.stringify({variant:trace.variant,index:trace.index,oracle:trace.oracle,returned:trace.returned,verificationComplete:trace.verificationComplete,observationEnd:trace.observationEnd,browserEndLower:trace.browserEndLower,browserEndUpper:trace.browserEndUpper,mode,...result}));}}
 if(n!==6)throw Error("Expected six real traces per variant: "+file+" got "+n);
}
