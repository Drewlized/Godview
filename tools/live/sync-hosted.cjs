// Store only aggregate counts and a link. No transcript, screenshots or workflow log on disk.
const fs=require("node:fs"),path=require("node:path"),{execFileSync}=require("node:child_process");
const {parseHosted}=require("./hosted.cjs");
const cwd=path.resolve(__dirname,"../.."),dir=path.join(cwd,"artifacts/live");
const run=(program,args)=>execFileSync(program,args,{cwd,encoding:"utf8",windowsHide:true,timeout:30000,maxBuffer:5e6});
const head=run("git",["rev-parse","HEAD"]).trim();
function publish(revision,id,state,log){
  if(head!==revision || !/^\d+$/.test(String(id)) || !["success","failure","running","cancelled"].includes(state))throw Error("Unexpected hosted revision or run");
  const done=["success","failure"].includes(state),stats=done?parseHosted(log):{};
  const passed=state==="success" && stats.complete && stats.backgroundPassed && stats.lastClickPassed &&
    stats.wrong===0 && stats.noEffect===0 && stats.needless===0 && stats.count+stats.unsupported===stats.total;
  const result={...stats,revision,at:new Date().toISOString(),state:done?(passed?"passed":"failed"):state==="running"?"running":"interrupted",
    artifactUrl:"https://github.com/Drewlized/Godview/actions/runs/"+id};
  fs.mkdirSync(dir,{recursive:true});
  const temp=path.join(dir,"hosted-"+process.pid+".tmp");
  fs.writeFileSync(temp,JSON.stringify(result));fs.renameSync(temp,path.join(dir,"hosted.json"));
  console.log(JSON.stringify(result));
}
if(process.argv[2]==="--stdin"){
  publish(process.argv[3],process.argv[4],process.argv[5],fs.readFileSync(0,"utf8"));
}else{
  const repo="Drewlized/Godview";
  const [current]=JSON.parse(run("gh",["run","list","-R",repo,"--workflow","focus-windows.yml","--commit",head,"--limit","1",
    "--json","databaseId,headSha,status,conclusion"]));
  if(!current)throw Error("No Windows focus run for HEAD.");
  const state=current.status==="completed"?current.conclusion:"running";
  const log=state==="running"?"":run("gh",["run","view","-R",repo,String(current.databaseId),"--log"]).replace(/^[^\n]*?\t[^\n]*?\t/gm,"");
  publish(current.headSha,current.databaseId,state,log);
}
