import {score} from './score.mjs';
import {spawn} from 'node:child_process';
import {readFileSync as read, existsSync, rmSync, appendFileSync} from 'node:fs';
import {setTimeout as delay} from 'node:timers/promises';
import {pathToFileURL} from 'node:url';
import {resolve} from 'node:path';
import {once} from 'node:events';
import assert from 'node:assert/strict';

const root = 'tests/practice/';
const guide = read(root+'README.md','utf8');
const rows = [];
for (const match of guide.matchAll(/^## .*?\(([^)]+)\)\s+((?:- .*\n?){5})/gm)) {
  const [_, file, lines] = match;
  const cases = lines.trim().split('\n').map(x=>x.slice(2).split(' → '));
  for (let i=0; i<5; i++) rows.push({file, slot:i, request:cases[i][0], expected:cases[i][1]});
}
assert.equal(rows.length,200);
assert.equal(new Set(rows.map(x=>x.file)).size,40);
for (const [i,row] of rows.entries()) {
  assert(row.request && row.expected);
  if(row.slot===0) assert(row.request.includes(row.expected.slice(11,-7)));
  if(row.slot===1) assert(row.request.includes(row.expected.split('“')[1].split('”')[0]));
  if(row.slot===2) assert(row.request.includes(row.expected.slice(5).split(', leaving')[0]));
  if(row.slot===3) assert(/Open/.test(row.request) && /Ask which/.test(row.expected));
}
// The previous guide also contained an extra literal first request per page.
// Keep those distinct transcripts as supplemental trials without shifting the oracle.
if(process.env.EXTRA==='yes') {
  for(const row of rows.slice().filter(x=>x.slot===0))
    rows.push({...row,request:'Click '+row.expected.slice(11,-7),supplemental:true});
}
if (process.argv.includes('--lint')) process.exit(0);

async function until(fn, ms=8000) {
  const end=Date.now()+ms;
  do {
    const v=await fn();
    if(v) return v;
    await delay(50);
  } while(Date.now()<end);
  throw Error('condition timed out: '+fn.toString().slice(0,100));
}
const profile=process.env.PRACTICE_PROFILE;
const portFile=profile+'/DevToolsActivePort';
await until(()=>existsSync(portFile),30000);
const port=read(portFile,'utf8').split('\n')[0];
const tab=await until(async()=> (await (await fetch('http://127.0.0.1:'+port+'/json/list')).json()).find(x=>x.type==='page'));
const socket=new WebSocket(tab.webSocketDebuggerUrl);
await once(socket,'open');
let seq=0;
const replies=new Map();
socket.onmessage=e=>{
  const {id,result,error}=JSON.parse(e.data);
  replies.get(id)?.(error,result);
  replies.delete(id);
};
function call(method,params={}) {
  return new Promise((ok,fail)=>{
    const id=++seq;
    replies.set(id,(e,r)=>e?fail(Error(e.message)):ok(r));
    socket.send(JSON.stringify({id,method,params}));
    setTimeout(()=>{if(replies.delete(id)) fail(Error(method+' timeout'));},5000).unref();
  });
}
async function js(expression) {
  const r=await call('Runtime.evaluate',{expression,returnByValue:true});
  return r.result?.value;
}
async function trial(row,id) {
  const url=pathToFileURL(process.env.PRACTICE_DIR+'/'+row.file).href+'?turn='+id;
  await call('Page.navigate',{url});
  await call('Page.bringToFront');
  await until(()=>js('location.href==='+JSON.stringify(url)+' && document.readyState==="complete" && !!window.events && (!document.querySelector("video") || film.currentTime>0)'));
  const title=await js('document.querySelector("aside button")?.click(); events.length=0; log.replaceChildren();document.title');
  rmSync('turn.json',{force:true});
  const app=spawn(resolve('out/Godview.exe'),[],{env:{...process.env,BROWSER_PID:process.env.BROWSER_PID,PAGE_TITLE:title,UTTERANCE:row.request},timeout:26000});
  const [exit]=await once(app,'exit');
  const data=existsSync('turn.json')?JSON.parse(read('turn.json','utf8')):{error:'exit '+exit};
  const page=await js('({url:location.href,events:window.events,field:field.value,output:result.textContent,paused:document.querySelector("video")?.paused,dialog:details.open,menu:!options.hidden})');
  return {id,...row,...data,page,same:page?.url===url};
}
let errors=0;
try {
  for (const [i,row] of rows.entries()) {
    if (i>=Number(process.env.LIMIT || 200)) break;
    let item;
    try {item=await trial(row,i+1);} catch(e) {item={id:i+1,...row,error:String(e)};}
    item.outcome=score(item);
    appendFileSync('results.jsonl',JSON.stringify(item)+'\n');
    console.log('CASE',item.id,item.outcome,JSON.stringify([item.error??item.answer,item.mode,item.page?.field,item.page?.events?.filter(x=>x.type==='click').map(x=>x.target)]));
    if (item.error && ++errors>=5 && i<10) throw Error('Startup failures');
  }
} finally {
  socket.close();

}
const totals={};
for(const line of read('results.jsonl','utf8').trim().split('\n')) {
  const r=JSON.parse(line);
  const category=r.supplemental?'extra':r.outcome;
  totals[category]=(totals[category]||0)+1;
}
console.log('TOTALS',JSON.stringify(totals));
if(errors || totals['unexpected-effect'] || totals.navigation) process.exitCode=1;
