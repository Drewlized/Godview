"use strict";
// Test-only shadow replay. Does not dispatch input or establish actual completion.
function evaluate(trace, mode) {
  const polls=trace.polls.slice().sort((a,b)=>a.t-b.t), events=trace.events.slice().sort((a,b)=>a.t-b.t);
  let last=trace.initial, changedAt=null, stable=0, size=null, next=0, count=0, eventIndex=0, valid=true;
  for(const p of polls) {
    if(p.t<0||p.t>1200) continue;
    let wake=false;
    while(eventIndex<events.length&&events[eventIndex].t<=p.t){
      const e=events[eventIndex++]; if(e.t>=0&&Number.isFinite(e.value))wake=true;
    }
    if(p.t<next&&!(mode==="event"&&wake))continue;
    count++;
    if(!p.valid||!Number.isFinite(p.pos)||!Number.isFinite(p.size)||p.pos<0||p.pos>100||p.size<0||p.size>100||
       (size!==null&&p.size!==size)||(p.pos-trace.initial)*trace.direction<0){valid=false;break;}
    size=p.size;
    if(p.pos!==last){changedAt=p.t;stable=0;last=p.pos;}else stable++;
    const moved=(p.pos-trace.initial)*trace.direction>0, quiet=changedAt!==null?p.t-changedAt:0;
    let ok=false;
    if(mode==="fixed")ok=p.t>=660&&count>=23&&stable>=4;
    if(mode==="adaptive"||mode==="event")ok=p.t>=660&&quiet>=120&&stable>=4;
    if(mode==="progress")ok=quiet>=180&&stable>=3;
    if(mode==="provider")ok=trace.providerComplete!=null&&p.t>=trace.providerComplete&&quiet>=90&&stable>=2;
    if(moved&&ok)return {at:p.t,polls:count,early:trace.oracle==null?null:p.t<trace.oracle,invalid:false};
    next=p.t+((mode==="adaptive"||mode==="event")?(moved&&quiet>=90?60:30):30);
  }
  return {at:null,polls:count,early:null,invalid:!valid};
}
function synthetic(name,moves,oracle,options={}){
  const polls=[];let pos=options.initial??0;
  for(let t=0;t<=1200;t+=30){for(const [at,value] of moves)if(at===t)pos=value;
    polls.push({t,pos,size:options.rangeAt!=null&&t>=options.rangeAt?20:10,valid:options.invalidAt==null||t<options.invalidAt});}
  return {name,initial:options.initial??0,direction:options.direction??1,polls,events:options.events??[],oracle,providerComplete:options.providerComplete};
}
function selfTest(log){
 const cases=[
 synthetic("ordinary",[[150,5],[300,10]],330,{events:[{t:150,value:5},{t:300,value:10}],providerComplete:330}),
 synthetic("delayed",[[390,10]],420),
 synthetic("inertia-pause",[[120,5],[570,10]],600,{events:[{t:120,value:5}]}),
 synthetic("duplicate-stale",[[300,10]],330,{events:[{t:-30,value:90},{t:0,value:0},{t:30,value:90},{t:30,value:90}]}),
 synthetic("missing",[[180,10]],210),
 synthetic("boundary",[],null,{events:[{t:60,value:10}]}),
 synthetic("navigation",[[120,5]],null,{invalidAt:150}),
 synthetic("range-change",[[120,5]],null,{rangeAt:150}),
 synthetic("cancel-or-takeover",[[120,5]],null,{invalidAt:150}),
 synthetic("wrong-direction",[[120,0]],null,{initial:10,direction:1}),
 synthetic("reverse",[[150,5],[300,0]],330,{initial:10,direction:-1,providerComplete:330})];
 for(const c of cases)for(const m of ["fixed","adaptive","event","progress","provider"]){
  const r=evaluate(c,m);
  if(["boundary","navigation","range-change","cancel-or-takeover","wrong-direction"].includes(c.name)&&r.at!==null)throw Error(c.name+" accepted by "+m);
  if(c.name==="inertia-pause"&&m==="progress"&&r.early!==true)throw Error("Expected premature progress-only completion not reproduced");
  if(c.name==="duplicate-stale"&&r.at!==null&&r.at<300)throw Error("Event-only completion");
  if(m==="provider"&&c.providerComplete==null&&r.at!==null)throw Error("Fabricated provider completion");
  log("REPLAY_SYNTHETIC "+JSON.stringify({scenario:c.name,mode:m,...r}));
 }
 return cases.length*5;
}
console.log("REPLAY_ASSERTIONS "+selfTest(console.log));
const fs=require("node:fs");
for(const file of process.argv.slice(2)){
 const raw=fs.readFileSync(file); const data=raw[0]===255&&raw[1]===254?raw.toString("utf16le"):raw.toString("utf8");
 let n=0; for(const line of data.split(/\r?\n/)){const at=line.indexOf("SETTLE_TRACE ");if(at<0)continue;const trace=JSON.parse(line.slice(at+13));n++;
 for(const mode of ["fixed","adaptive","event","progress","provider"]){const result=evaluate(trace,mode);console.log("REPLAY_REAL "+JSON.stringify({variant:trace.variant,index:trace.index,oracle:trace.oracle,returned:trace.returned,mode,...result}));}}
 if(n!==6)throw Error("Expected six real traces per variant: "+file+" got "+n);
}
