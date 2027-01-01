"use strict";
const assert=require("node:assert/strict");
const {parseHosted}=require("./hosted.cjs");
const rows=[];
for(const scenario of ["behind","minimized","monitor","tab","bar","closed","popup","equal"]){
  for(const command of ["click Demo","type violet","scroll down","go back"]){
    const words=(command==="go back" || ["bar","closed"].includes(scenario)?"":"in Alpha, ")+command;
    const status=rows.length<7?"right":rows.length<20?"no-effect":"unsupported";
    rows.push("CASE "+scenario+" | "+words+" | "+status+" | foregroundAlpha=True | {}");
  }
}
for(const key of ["duplicate","deadline","rename","mode","position","language","missing"]){
  rows.push("EXTRA "+key+" | command | "+(key==="missing"?"fail":"pass")+" | detail");
}
rows.push("LASTCLICK pass | handoff=false neutral=1 Alpha=1 Beta=0",
  "SUMMARY right=7 wrong=0 no-effect=13 clarification=0 unsupported=12 error=0 extraPassed=6/7 needlessQuestions=0",
  "CASE Chrome click Demo | 25ms result=ok prompts=0 choice=0","Browser scenarios 7/7 passed");
const log=rows.join("\n");
const expected={right:7,wrong:0,noEffect:13,unsupported:12,needless:0,total:47,browserPassed:7,browserTotal:7,
  backgroundPassed:true,extraPassed:6,extraTotal:7,lastClickPassed:true,count:21,complete:true};
assert.deepEqual(parseHosted(log),expected);
assert.deepEqual(parseHosted(rows.concat(rows).map(line=>"2027-01-01T18:00:00.0000000Z "+line).join("\r\n")),expected);
assert.equal(parseHosted(log.replace("foregroundAlpha=True","foregroundAlpha=False")).backgroundPassed,false);
assert.equal(parseHosted(log.replace("foregroundAlpha=True","other | foregroundAlpha=True")).backgroundPassed,false);
assert.equal(parseHosted(log.replace("right","wrong")).backgroundPassed,false);
assert.equal(parseHosted(log.replace("neutral=1","neutral=0")).lastClickPassed,false);
assert.equal(parseHosted(log.replace("handoff=false","handoff=true")).lastClickPassed,false);
assert.equal(parseHosted(log.replace("7/7 passed","3/7 passed")).count,17);
assert.equal(parseHosted(log.replace("right=7","right=8")).complete,false);
assert.equal(parseHosted(rows.slice(1).join("\n")).complete,false);
assert.equal(parseHosted(rows.slice(-3).join("\n")).right,0);
assert.equal(parseHosted(log+"\n"+rows[0].replace("right","wrong")).complete,false);
assert.equal(parseHosted("").count,0);
console.log("Hosted log parser checks passed");
