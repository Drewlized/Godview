// Gives GODVIEW one published Skydive-Arena task and keeps the test's own score. Used by play.cjs on a disposable Windows computer.
// Stops when the window is closed, on Ctrl+C here, and on POST /stop.
const fs=require('fs'),path=require('path'),http=require('http'),readline=require('readline'),{spawn}=require('child_process');
const {open,wait}=require('./browser.cjs'),arena=require('./arena.cjs');
const LIMIT=25*60e3,START_WAIT=120e3;

// Resolves when someone wants to stop. Nothing may start until this is listening.
async function stopper({esc=true}={}){
  let fire;const stopped=new Promise(r=>fire=r);const ends=[];
  const s={stopped,why:null,stop(why){if(!s.why){s.why=why;fire(why);}},close(){for(const f of ends)f();}};
  const rl=readline.createInterface({input:process.stdin});rl.on('line',()=>s.stop('Enter in the runner'));ends.push(()=>rl.close());
  const sig=()=>s.stop('Ctrl+C in the runner');process.on('SIGINT',sig);process.on('SIGTERM',sig);ends.push(()=>{process.off('SIGINT',sig);process.off('SIGTERM',sig);});
  if(esc){
    if(process.platform!=='win32')throw Error('Esc can only be watched on Windows.');
    const p=spawn('powershell.exe',['-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'stopkey.ps1')],{stdio:['ignore','pipe','ignore'],windowsHide:true});
    let closing=false;ends.push(()=>{closing=true;p.kill();});
    await new Promise((ok,no)=>{
      const late=setTimeout(()=>no(Error('The Esc key could not be watched, so nothing was started.')),20000);
      p.on('error',()=>no(Error('The Esc key could not be watched, so nothing was started.')));
      p.stdout.on('data',d=>{if(/READY/.test(d)){clearTimeout(late);ok();}if(/ESC/.test(d))s.stop('Esc');});
      // Losing the watcher means Esc no longer works, so that ends the run too.
      p.on('exit',()=>{clearTimeout(late);if(!closing)s.stop(s.why||'the Esc watcher ended');no(Error('The Esc key could not be watched, so nothing was started.'));});
    }).catch(e=>{s.close();throw e;});
  }
  return s;
}
// A test program can take the person's place: GET /request gives the words, POST /stop ends the run.
async function desk(info,stop){
  const server=http.createServer((q,r)=>{
    if(q.headers.host!==`127.0.0.1:${server.address().port}`){r.statusCode=403;return r.end();}
    r.setHeader('content-type','application/json');
    if(q.method==='GET'&&q.url==='/request')return r.end(JSON.stringify(info));
    // Other web pages cannot send this type here, because this server never gives them permission.
    if(q.method==='POST'&&q.url==='/stop'&&q.headers['content-type']==='application/json'){stop.stop('GODVIEW was told to stop');return r.end('{}');}
    r.statusCode=404;r.end();
  });
  await new Promise(r=>server.listen(0,'127.0.0.1',r));
  return {url:`http://127.0.0.1:${server.address().port}`,close:()=>{server.closeAllConnections();return new Promise(r=>server.close(r));}};
}

async function run({id,dir,out,graphics='software',headless=false,esc=true,rehearse=false,count=10,meta={},onReady,say=console.log,startWait=START_WAIT,limit=LIMIT,size={}}){
  const task=arena.TASKS.find(t=>t.id===id);if(!task)throw Error('No such task: '+id);
  arena.verify(dir);
  if(!rehearse)fs.mkdirSync(out,{recursive:true});
  const stop=await stopper({esc});let site,view,box;
  const record={task:id,code:task.code,name:task.name,date:new Date().toISOString(),...meta,arena:arena.COMMIT,graphics,outcome:null,score:null};
  const halt=stop.stopped.then(why=>{throw Object.assign(Error(why),{halt:true});});halt.catch(()=>{});
  const or=p=>Promise.race([p,halt]);
  try{
    site=await arena.serve(dir);
    view=await open({headless,graphics,...size});view.exited.then(()=>stop.stop('the test window was closed'));
    record.browser=view.product;
    const ready=await or(arena.prepare(view.page,site.url,id));
    record.settings=ready.settings;record.request=ready.prompt;record.view=await view.page.run('({width:innerWidth,height:innerHeight,scale:devicePixelRatio})');
    record.view_matches=record.view.width===1280&&record.view.height===800;
    if(!record.view_matches)say(`Note: the page is ${record.view.width} x ${record.view.height}, not 1280 x 800.`);
    for(let i=count;i>0;i--){if(i===count||i<=3)say(`${task.name} is ready. GODVIEW may begin in ${i}. Press Esc to stop.`);await or(wait(1000));}
    if(rehearse){record.outcome='rehearsed';say('The window opened, the settings are right, and it will now close. Nothing was scored.');return record;}
    box=await desk({task:id,name:task.name,request:ready.prompt},stop);
    say(`\nGive GODVIEW these words:\n\n${ready.prompt}\n\nTest programs: GET ${box.url}/request, POST ${box.url}/stop`);
    onReady?.({page:view.page,url:box.url,stop,pid:view.pid,view:record.view,browser:view.product,request:ready.prompt});
    const from=Date.now();let began=0,s='ready';
    while(true){
      s=await or(arena.state(view.page,id));
      if(s!=='ready'&&!began){began=Date.now();record.start_after_ms=began-from;say('Started. The clock in the test does not wait.');}
      if(s==='done')break;
      if(!began&&Date.now()-from>startWait){record.outcome='never started';say('GODVIEW never pressed Start. No score was made.');return record;}
      if(began&&Date.now()-began>limit)throw Error('The test ran far longer than it should.');
      await or(wait(300));
    }
    record.log=path.join('logs',record.date.replace(/[:.]/g,'-')+'-'+id);fs.mkdirSync(path.join(out,record.log),{recursive:true});
    const log=await or(arena.exportLog(view.page,id,path.join(out,record.log))),r=arena.read(id,log);
    Object.assign(record,{seconds:Math.round((Date.now()-began)/1000),rounds:r.rounds,voided:r.voided,seed:r.seed});
    // Leaving the window or losing sound voids a round. Such a run has no score and must be repeated.
    if(r.complete&&r.player==='agent'){record.outcome='finished';record.score=r.score;}
    else record.outcome='not valid';
    say(record.outcome==='finished'?`Score: ${r.score} of 1,000`:`No score: ${r.voided} round(s) were void or the run was incomplete.`);
    return record;
  }catch(e){
    // The page can report the closed window before the browser process has ended.
    if(e.message==='The test window closed.')stop.stop('the test window was closed');
    if(!e.halt&&!stop.why){record.outcome='broken';record.why=e.message;throw e;}
    record.outcome='stopped';record.why=stop.why||e.message;say(`Stopped: ${record.why}. This run has no score.`);return record;
  }finally{
    // The window goes first. Everything else can wait.
    await view?.close();
    stop.close();await box?.close();await site?.close();
    if(!rehearse&&record.outcome)fs.appendFileSync(path.join(out,'runs.jsonl'),JSON.stringify(record)+'\n');
  }
}
module.exports={run,stopper};
