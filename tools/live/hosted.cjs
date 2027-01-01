"use strict";

// Read only records emitted by the hosted focus fixtures. Repeated output
// (including the failure tail) is one observation, never another success.
function parseHosted(log) {
  const cases=new Map(),extras=new Map(),reports=new Map();
  const statuses=["right","wrong","no-effect","clarification","unsupported","error"];
  let conflict=false;
  function record(map,key,value){
    if(map.has(key) && map.get(key)!==value){
      conflict=true;
      map.set(key,null);
    }else map.set(key,value);
  }
  for(const raw of String(log??"").split(/\r?\n/)){
    const line=raw.replace(/\x1b\[[\d;]*m/g,"").trim().replace(/^\d{4}-\d\d-\d\dT[\d:.]+Z\s+/,"");
    const row=/^(CASE|EXTRA) (\S+) \| ([^|]+?) \| ([\w-]+) \| (.*)$/.exec(line);
    if(row){
      const [,kind,key,words,status,detail]=row;
      if(kind==="CASE" && statuses.includes(status)){
        const foreground=/(?:^|\s)foregroundAlpha=True(?:\s|$)/.test(detail.split(" | ")[0]);
        record(cases,key+" | "+words,status+(foreground?" front":""));
      }else if(kind==="EXTRA" && ["pass","fail","error","unsupported"].includes(status)){
        record(extras,key,status+" "+words);
      }
    }else if(/^LASTCLICK (pass|fail) \| /.test(line)){
      record(reports,"last",/^LASTCLICK pass \| handoff=false neutral=1(?:\s|$)/.test(line));
    }else if(/^Browser scenarios \d+\/7 passed$/.test(line)){
      const passed=Number(line.match(/\d+/)[0]);
      if(passed<=7)record(reports,"browser",passed);
    }else if(/^SUMMARY(?: [\w-]+=\d+(?:\/\d+)?)+$/.test(line)){
      record(reports,"summary",line);
    }
  }
  const summary=Object.fromEntries((reports.get("summary")||"").split(/\s+/).slice(1).map(s=>s.split("=")));
  const tally=Object.fromEntries(statuses.map(status=>[status,0]));
  for(const result of cases.values())if(result)tally[result.split(" ")[0]]++;
  const extraPassed=[...extras.values()].filter(value=>value?.startsWith("pass ")).length;
  const browserPassed=reports.get("browser")??0,lastClickPassed=reports.get("last")===true;
  const backgroundPassed=cases.get("behind | in Alpha, click Demo")==="right front";
  const complete=!conflict && cases.size===32 && extras.size===7 && reports.has("last") &&
    reports.has("browser") && statuses.every(key=>summary[key]===String(tally[key])) &&
    summary.extraPassed===extraPassed+"/7" && /^\d+$/.test(summary.needlessQuestions);
  return {right:tally.right,wrong:tally.wrong,noEffect:tally["no-effect"],unsupported:tally.unsupported,
    needless:Number(summary.needlessQuestions??0),total:47,browserPassed,browserTotal:7,backgroundPassed,
    extraPassed,extraTotal:7,lastClickPassed,count:tally.right+extraPassed+browserPassed+Number(lastClickPassed),complete};
}
module.exports={parseHosted};
