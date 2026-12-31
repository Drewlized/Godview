import {score} from './score.mjs';
import {spawn} from 'node:child_process';
import {readFileSync as read, existsSync, rmSync, appendFileSync} from 'node:fs';
import {setTimeout as delay} from 'node:timers/promises';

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
import {createServer} from 'node:http';
const port=Number(process.env.PRACTICE_PORT);
const origin='http://127.0.0.1:'+port;
let next, snapshot, tick=0;
function report() {
  const id=Number(location.search.slice(1));
  const video=document.querySelector('video');
  document.querySelector('aside button')?.click();
  window.events.length=0;
  document.getElementById('log').replaceChildren();
  async function pulse(){
    const info={
      id, title:document.title, url:location.href, events:window.events,
      field:document.getElementById('field').value, output:document.getElementById('result').textContent,
      ready:!video || video.currentTime>0, paused:video?.paused,
      dialog:document.getElementById('details').open, menu:!document.getElementById('options').hidden
    };
    const reply=await fetch('/status',{method:'POST',body:JSON.stringify(info)});
    const target=await reply.text();
    if(target && location.href!==target) location.replace(target);
    else setTimeout(pulse,100);
  }
  pulse();
}
const files=new Set(rows.map(r=>r.file));
const server=createServer(async(req,res)=>{
  const file=req.url.split('?')[0].slice(1);
  res.setHeader('Cache-Control','no-store');
  if(req.headers.host!==origin.slice(7)){res.writeHead(400);return res.end();}
  if(file==='status' && req.method==='POST' && req.headers.origin===origin){
    let buf='';
    for await(const chunk of req) buf+=chunk;
    snapshot=JSON.parse(buf);
    tick++;
    return res.end(next);
  }
  if(file===''){res.writeHead(302,{Location:next});return res.end();}
  if(files.has(file)){
    res.setHeader('Content-Type','text/html; charset=utf-8');
    return res.end(read(root+file,'utf8').replace('</body>','<script>('+report.toString()+')()</script></body>'));
  }
  if(['style.css','page.js'].includes(file)){
    res.setHeader('Content-Type',file.endsWith('css')?'text/css':'text/javascript');
    return res.end(read(root+file));
  }
  res.writeHead(404);res.end();
});
server.listen(port,'127.0.0.1');
await once(server,'listening');
async function trial(row,id) {
  const url=next=origin+'/'+row.file+'?'+id;
  if(id===1){
    appendFileSync('ready.txt','listening');
    await until(()=>existsSync('pid.txt'),60000);
    process.env.BROWSER_PID=read('pid.txt','utf8').trim();
  }
  await until(()=>snapshot?.id===id && snapshot.ready,id===1?40000:8000);
  const title=snapshot.title;
  rmSync('turn.json',{force:true});
  const app=spawn(resolve('out/Godview.exe'),[],{env:{...process.env,BROWSER_PID:process.env.BROWSER_PID,PAGE_TITLE:title,UTTERANCE:row.request},timeout:26000});
  const [exit]=await once(app,'exit');
  const data=existsSync('turn.json')?JSON.parse(read('turn.json','utf8')):{error:'exit '+exit};
  const before=tick;
  await until(()=>tick>before+1 && snapshot.id===id,4000);
  const page=snapshot;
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
  server.close();

}
const totals={};
for(const line of read('results.jsonl','utf8').trim().split('\n')) {
  const r=JSON.parse(line);
  const category=r.supplemental?'extra':r.outcome;
  totals[category]=(totals[category]||0)+1;
}
console.log('TOTALS',JSON.stringify(totals));
if(errors || totals['unexpected-effect'] || totals.navigation) process.exitCode=1;
