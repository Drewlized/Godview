// Read-only loopback view. This process never fetches, checks out code, starts
// tests or reads task history. The verification runner writes results separately.
const http=require("node:http"),fs=require("node:fs"),path=require("node:path");
const {execFileSync}=require("node:child_process");
const root=path.resolve(__dirname,"../..");
const port=Number(process.env.GODVIEW_PORT||48137);
const host="127.0.0.1";
const git=(...args)=>{
  try{return execFileSync("git",args,{cwd:root,windowsHide:true,encoding:"utf8",timeout:1800,stdio:["ignore","pipe","ignore"]}).trim();}
  catch{return "";}
};
let last=0,info={};
function status(){
  if(Date.now()-last>3500){
    const [head,main]=git("rev-parse","HEAD","refs/remotes/origin/main").split(/\r?\n/);
    const history=info.head===head?info.history:git("log","-5","--format=%H%x09%s","--","src","tests","tools/live")
      .split(/\r?\n/).filter(line=>/^[a-f0-9]{40}\t/.test(line))
      .map(line=>({sha:line.slice(0,40),subject:line.slice(41,201)}));
    info={head,main,history,branch:git("branch","--show-current")};
    last=Date.now();
  }
  try{
    let results={};
    try{results=JSON.parse(fs.readFileSync(path.join(root,"artifacts/live/results.json"),"utf8").replace(/^\uFEFF/,""));}
    catch(e){if(e.code!=="ENOENT")throw e;}
    if(!results || typeof results!=="object" || Array.isArray(results))throw Error("Invalid results");
    delete results["windows-hosted"];
    const hosted=path.join(root,"artifacts/live/hosted.json");
    if(fs.existsSync(hosted)){
      const item=JSON.parse(fs.readFileSync(hosted,"utf8"));
      if(item && /^[0-9a-f]{40}$/.test(item.revision) && /^https:\/\/github\.com\/Drewlized\/Godview\/actions\/runs\/\d+$/.test(item.artifactUrl)){
        if(item.state==="running" && Date.now()-Date.parse(item.at)>25*60*1000)item.state="interrupted";
        results["windows-hosted"]=item;
      }
    }
    const running=fs.existsSync(path.join(root,"artifacts/live/verify.lock"));
    for(const item of Object.values(results)){
      if(!item || !/^[0-9a-f]{7,40}$/.test(item.revision))throw Error("Invalid revision");
      if(!info.head?.startsWith(item.revision))item.state="earlier";
      else if(item!==results["windows-hosted"] && item.state==="running" && (!running || Date.now()-Date.parse(item.at)>20*60*1000))item.state="interrupted";
    }
    return {...info,results,time:Date.now()};
  }catch(err){return {...info,results:{},error:err.code!=="ENOENT",time:Date.now()};}
}
function queue(){
  const source=fs.readFileSync(path.join(root,"docs/WORK-QUEUE.md"),"utf8");
  const rows=[],ids=new Set();
  let tables=0,separator=false;
  for(const line of source.split(/\r?\n/).map(s=>s.trim())){
    if(!line.startsWith("|"))continue;
    const cells=line.slice(1,-1).split("|").map(s=>s.trim());
    if(!line.endsWith("|") || cells.length!==5 || cells.includes(""))throw Error("Invalid queue row");
    if(separator){
      if(!cells.every(s=>/^-{3,}$/.test(s)))throw Error("Invalid queue separator");
      separator=false;
      continue;
    }
    if(cells.join("|")==="ID|Lane|Check|Task|Short note"){
      tables++;
      separator=true;
      continue;
    }
    const [id,lane,check,task,note]=cells;
    if(!tables || !/^[A-Z0-9]+-\d+$/.test(id) || ids.has(id))throw Error("Invalid queue ID");
    ids.add(id);
    rows.push({id,lane,check,task,note});
  }
  if(tables!==2 || separator || !rows.length)throw Error("Incomplete queue");
  return rows;
}
const server=http.createServer((req,res)=>{
  res.setHeader("Cache-Control","no-store");
  res.setHeader("X-Content-Type-Options","nosniff");
  res.setHeader("Content-Security-Policy","default-src 'none'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'");
  if(req.headers.host!==host+":"+port || req.method!=="GET"){res.writeHead(403);res.end();return;}
  if(req.url==="/status"){res.writeHead(200,{"Content-Type":"application/json"});res.end(JSON.stringify(status()));return;}
  if(req.url==="/queue"){
    res.setHeader("Content-Type","application/json");
    try{res.end(JSON.stringify(queue()));}
    catch{res.writeHead(503);res.end('{"error":true}');}
    return;
  }
  if(req.url!=="/"){res.writeHead(404);res.end();return;}
  fs.readFile(path.join(__dirname,"index.html"),(err,data)=>{
    res.writeHead(err?503:200,{"Content-Type":"text/html; charset=utf-8"});res.end(err?"Dashboard unavailable":data);
  });
});
server.listen(port,host,()=>console.log("GODVIEW  http://"+host+":"+port+"/"));
