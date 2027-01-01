const assert=require("node:assert/strict"),fs=require("node:fs"),path=require("node:path"),vm=require("node:vm");

// Execute the server with no network, repository or results access.
const head="abcd1234".repeat(5),main="897aa1dd".repeat(5);
let json="",locked=false,handle,markdown;
const mocks={
  "node:path":path,
  "node:http":{createServer:fn=>{handle=fn;return {listen(){}};}},
  "node:fs":{readFileSync:file=>path.basename(file)==="WORK-QUEUE.md"?markdown:json,existsSync:()=>locked},
  "node:child_process":{execFileSync:(_,args)=>({
    "rev-parse":head+"\n"+main,
    log:head+"\tFixture commit",
    branch:"fixture"
  })[args[0]]}
};
const context={__dirname,process:{env:{}},require(name){
  assert.ok(Object.hasOwn(mocks,name),"Unexpected dependency "+name);
  return mocks[name];
}};
vm.runInNewContext(fs.readFileSync(path.join(__dirname,"server.cjs"),"utf8"),context);
function snapshot(state,revision=head.slice(0,8),at=new Date().toISOString()){
  json=JSON.stringify({test:{state,revision,at,count:state==="running"?null:17}});
  return context.status();
}
const current=snapshot("passed");
assert.equal(current.head,head);
assert.equal(current.main,main);
assert.equal(current.branch,"fixture");
assert.equal(current.history[0].sha,head);
assert.equal(current.results.test.state,"passed");
assert.equal(current.results.test.count,17);
assert.equal(snapshot("passed",main.slice(0,8)).results.test.state,"earlier");
assert.equal(snapshot("failed").results.test.state,"failed");
assert.equal(snapshot("running").results.test.state,"interrupted");
locked=true;
assert.equal(snapshot("running").results.test.state,"running");
assert.equal(snapshot("running",head,new Date(0).toISOString()).results.test.state,"interrupted");
for(const broken of ["{","null","[]",'{"test":{"revision":"invalid","state":"passed"}}']){
  json=broken;
  const result=context.status();
  assert.equal(result.error,true);
  assert.equal(Object.keys(result.results).length,0);
}
console.log("Passed dashboard checks for current, earlier, failed, stopped, running, expired and malformed snapshots.");

function request(method="GET",host="127.0.0.1:48137"){
  const res={code:200,setHeader(){},writeHead(code){this.code=code;},end(body){this.body=body;}};
  handle({method,headers:{host},url:"/queue"},res);
  return res;
}
const header="| ID | Lane | Check | Task | Short note |\r\n| --- | --- | --- | --- | --- |";
markdown=[header,"| QA-01 | QA |  voice-trust | Test voice |  Check once. |",
  "", "## Further acceptance work","",header,"| P0-02 | Lead | Hardware | Try input | Keep case. |"].join("\r\n");
const response=request();
assert.equal(response.code,200);
assert.deepEqual(JSON.parse(response.body),[
  {id:"QA-01",lane:"QA",check:"voice-trust",task:"Test voice",note:"Check once."},
  {id:"P0-02",lane:"Lead",check:"Hardware",task:"Try input",note:"Keep case."}
]);
assert.equal(request("POST").code,403);
assert.equal(request("GET","example.org").code,403);
for(const invalid of [markdown.replace("P0-02","QA-01"),markdown.replace("Keep case.",""),"bad data"]){
  markdown=invalid;
  assert.equal(request().code,503);
}
console.log("Passed queue checks for both tables, access restrictions and invalid rows.");
const dashboard=fs.readFileSync(path.join(__dirname,"index.html"),"utf8");
const inline=dashboard.split("<script>")[1].split("</script>")[0];
new vm.Script(inline);
const groups=JSON.parse(inline.split("const suites=")[1].split(";")[0]);
assert.equal(groups.length,31);
assert.equal(groups.filter(([id])=>id==="speech-smoke").length,1);
assert.equal(groups.filter(([id])=>id==="windows-hosted").length,1);
for(const name of ["focus-activation","focus-pulse"])assert.ok(groups.some(([id])=>id===name));
const evidence=vm.runInNewContext(inline.slice(inline.indexOf("function hostedEvidence("),inline.indexOf("function hostedDetails("))+"\nhostedEvidence");
const hostedCase=(state,backgroundPassed,revision=head)=>evidence({head,results:{"windows-hosted":{state,revision,backgroundPassed}}});
assert.equal(evidence({head,results:{}}).background,false);
for(const state of ["running","earlier","interrupted","waiting"])assert.equal(hostedCase(state,true).background,false);
for(const flag of [false,undefined,"true",1])assert.equal(hostedCase("passed",flag).background,false);
assert.equal(hostedCase("failed",true).state,"failed");
assert.equal(hostedCase("failed",true).background,true);
assert.equal(hostedCase("passed",true,head.slice(0,8)).background,true);
assert.equal(hostedCase("passed",true,main).background,false);
assert.equal(hostedCase("passed",true,main).finished,false);
console.log("Passed hosted Windows and IN-22 evidence checks.");
