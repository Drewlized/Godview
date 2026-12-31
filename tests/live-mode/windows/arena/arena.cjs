// The 13 published tasks, served from a checked local copy on this computer only.
const fs=require('fs'),path=require('path'),http=require('http'),crypto=require('crypto');
const COMMIT='534249bbfd4bccb3e56d906384c21806aca17037';
// From Table 9 of the paper and the test's own README. Used only for comparison.
const TASKS=[
  ['cups','A1','Where’s the Ball?',768,355],['penguin','A2','Draw a Way Home',716,316],['that','B1','That One!',994,330],
  ['chorus','B2','Catch the Chorus',430,93],['foley','B3','Foley Studio',938,52],['stop','C1','Not You!',972,680],
  ['studio','C2','Poster Partners',938,889],['courier','D1','Memory Express',1000,934],['festival','D2','Festival Manager',982,546],
  ['duet','E1','Play a Duet',754,37],['desk','E2','Deadline Desk',989,924],['mask','E3','Live Privacy Guard',799,277],
  ['robot','E4','Conveyor Robot',311,456]].map(([id,code,name,skydive,mini])=>({id,code,name,skydive,mini}));
const TYPES={'.html':'text/html; charset=utf-8','.js':'text/javascript; charset=utf-8','.css':'text/css; charset=utf-8','.png':'image/png','.json':'application/json','.txt':'text/plain; charset=utf-8'};
const list=()=>JSON.parse(fs.readFileSync(path.join(__dirname,'arena-files.json'),'utf8'));

// Every file that can be served must be exactly the one that was reviewed.
function verify(dir){
  const {files}=list(),bad=[];
  for(const [name,sum] of Object.entries(files)){
    let data;try{data=fs.readFileSync(path.join(dir,name));}catch{bad.push(name+' is missing');continue;}
    if(crypto.createHash('sha256').update(data).digest('hex')!==sum)bad.push(name+' is different');
  }
  if(bad.length)throw Error('This is not the reviewed copy of the test:\n  '+bad.join('\n  '));
}
async function serve(dir,change){
  const {files}=list(),server=http.createServer((q,r)=>{
    if(q.headers.host!==`127.0.0.1:${server.address().port}`||q.method!=='GET'){r.statusCode=403;return r.end();}
    const name=decodeURIComponent(q.url.split('?')[0]).slice(1)||'index.html';
    if(!Object.hasOwn(files,name)){r.statusCode=404;return r.end();}
    r.setHeader('content-type',TYPES[path.extname(name)]||'application/octet-stream');r.setHeader('cache-control','no-store');
    // The page may only talk to itself.
    r.setHeader('content-security-policy',"default-src 'self' 'unsafe-inline' 'unsafe-eval' blob: data:; connect-src 'self' blob: data:; form-action 'none'");
    const data=fs.readFileSync(path.join(dir,name));r.end(change?change(name,data):data);
  });
  await new Promise(r=>server.listen(0,'127.0.0.1',r));
  return {url:`http://127.0.0.1:${server.address().port}/`,close:()=>{server.closeAllConnections();return new Promise(r=>server.close(r));}};
}

// Put a task on its start screen with the published settings and read back what is really selected.
async function prepare(page,url,id){
  const cups=id==='cups';
  await page.send('Page.navigate',{url:url+(cups?'cups.html?lang=en':'?lang=en#'+id)});
  if(cups){
    await page.until(`document.querySelector('#btnStart')?.offsetParent&&document.readyState==='complete'`);
    await page.run(`(()=>{document.querySelector('#btnSettings').click();document.querySelector('#segPlayer [data-v=agent]').click();document.querySelector('#btnCloseSettings').click()})()`);
    await page.run(`document.querySelector('#agentGuide').click()`);
    const prompt=await page.until(`document.querySelector('#cupGuide #prompt')?.value`);
    await page.run(`document.querySelector('#guideClose').click()`);
    const set=await page.run(`({player:L.player,mode:L.mode,seed:L.seedMode,lang:document.documentElement.lang})`);
    if(set.player!=='agent'||set.mode!=='ladder'||set.seed!=='official'||!set.lang.startsWith('en'))throw Error('Unexpected settings '+JSON.stringify(set));
    return {prompt,settings:'AI Agent · Continuous · Official set'};
  }
  await page.until(`document.querySelector('#start')&&document.readyState==='complete'`);
  await page.run(`(()=>{document.querySelector('#choose').click();document.querySelector('#role [data-value=agent]').click();document.querySelector('#save').click()})()`);
  await page.run(`document.querySelector('#agentGuide').click()`);
  const prompt=await page.until(`document.querySelector('#settings #prompt')?.value`);
  await page.run(`document.querySelector('#settings #close').click()`);
  const settings=await page.run(`document.querySelector('#entrySum').textContent.replace('›','').trim()`);
  if(!/^AI Agent · (Advanced · )?Continuous · L1–5 · Official set$/.test(settings))throw Error('Unexpected settings: '+settings);
  return {prompt,settings};
}
const START={cups:`document.querySelector('#btnStart').click()`,other:`document.querySelector('#start').click()`};
// 'ready' before Start, 'running', or 'done' once the final results are on screen.
const state=(page,id)=>page.run(id==='cups'
  ?`document.querySelector('#rDownload')?.offsetParent?'done':document.body.classList.contains('inLobby')?'ready':'running'`
  :`document.querySelector('#download')?'done':document.querySelector('#start')?'ready':'running'`);

// Use the test's own "Save log" button, so the record is the published one and nothing is recalculated here.
async function exportLog(page,id,dir){
  const before=new Set(fs.readdirSync(dir));
  await page.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:path.resolve(dir)});
  await page.run(`document.querySelector('${id==='cups'?'#rDownload':'#download'}').click()`);
  for(let i=0;i<200;i++){
    const name=fs.readdirSync(dir).find(f=>!before.has(f)&&f.endsWith('.json'));
    if(name){try{return JSON.parse(fs.readFileSync(path.join(dir,name),'utf8'));}catch{}}
    await new Promise(r=>setTimeout(r,50));
  }
  throw Error('The test did not save its log.');
}
// One number per task, and whether it may be used.
function read(id,log){
  if(id==='cups'){
    const s=log.summary,rounds=log.rounds.map(r=>({level:r.level,score:r.points,of:r.score?.weight,voided:/void/.test(r.outcome)}));
    const voided=rounds.filter(r=>r.voided).length;
    return {score:s.score,rounds,voided,complete:rounds.length===10&&!voided,seed:log.seedBase,player:log.player.type};
  }
  const rounds=log.rounds.map(r=>({level:r.level,score:r.score,voided:r.voided,pass:r.pass,metrics:r.metrics}));
  const voided=rounds.filter(r=>r.voided).length;
  return {score:log.average,rounds,voided,complete:!!log.complete&&rounds.length===5&&!voided,seed:log.seed,player:log.role};
}
module.exports={COMMIT,TASKS,verify,serve,prepare,state,exportLog,read,START};
