// Ask every made-up question, one after the other, and time the first word.
//   node ask.cjs --url http://127.0.0.1:8080 --drawn <folder> --way today|new --who Qwen3-VL-4B --out <file> [--set build|final] [--only id,id]
const fs=require('fs'),path=require('path');
const opt=n=>{const i=process.argv.indexOf('--'+n);return i<0?undefined:process.argv[i+1];};
const drawn=opt('drawn'),out=opt('out'),url=opt('url')||'http://127.0.0.1:8080';
async function ask(body){
  const began=performance.now();let first=null,text='',timings=null;
  const r=await fetch(url+'/v1/chat/completions',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({model:'local',stream:true,...body,firstWord:undefined})});
  if(!r.ok)throw Error(r.status+' '+(await r.text()).slice(0,300));
  let rest='';const dec=new TextDecoder();
  for await(const part of r.body){
    rest+=dec.decode(part,{stream:true});const lines=rest.split('\n');rest=lines.pop();
    for(const l of lines){
      if(!l.startsWith('data: ')||l==='data: [DONE]')continue;
      const d=JSON.parse(l.slice(6)),t=d.choices?.[0]?.delta?.content;
      if(d.timings)timings=d.timings;
      if(t){text+=t;if(first===null&&(!body.firstWord||body.firstWord(text)))first=performance.now()-began;}
    }
  }
  return {text,timing:{first:Math.round(first??performance.now()-began),total:Math.round(performance.now()-began),read:timings?.prompt_n,kept:timings?.cache_n,wrote:timings?.predicted_n}};
}
(async()=>{
  const way=require(opt('way')==='today'?'./today.cjs':'./new.cjs'),only=opt('only')?.split(',');
  const done=fs.existsSync(out)?new Set(fs.readFileSync(out,'utf8').trim().split('\n').filter(Boolean).map(l=>JSON.parse(l).id)):new Set();
  for(const line of fs.readFileSync(path.join(drawn,'cases.jsonl'),'utf8').trim().split('\n')){
    const c=JSON.parse(line);
    if(done.has(c.id)||opt('set')&&c.set!==opt('set')||only&&!only.includes(c.id))continue;
    const picture=marked=>'data:image/jpeg;base64,'+fs.readFileSync(path.join(drawn,c.id+(marked?'-marked':'')+'.jpg')).toString('base64');
    const r=await way(c,{ask,picture,who:opt('who')});
    fs.appendFileSync(out,JSON.stringify({id:c.id,...r})+'\n');
    console.log(c.id,r.kind||'',r.used,r.steps.map(s=>s.first).join('+'),r.text.replace(/\n/g,' ').slice(0,150));
  }
  process.exit(0);
})().catch(e=>{console.error(e);process.exit(1);});
