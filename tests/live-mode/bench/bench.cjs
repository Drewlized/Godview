// Lets GODVIEW's live mode play a published Skydive-Arena task on a cloud computer. Linux only, never a person's PC.
// GODVIEW's part gets a picture, the computer's sound, a mouse, a keyboard, and the list of controls and texts that a
// browser gives to Windows' accessibility service. It gets no page code, no log and no score.
//   node bench.cjs --runner DIR --arena DIR --task stop --out DIR -- <arguments for the live mode bench program>
const fs=require('fs'),http=require('http'),path=require('path'),{spawn,execFileSync}=require('child_process');
const split=process.argv.indexOf('--'),a=process.argv.slice(2,split<0?undefined:split),rest=split<0?[]:process.argv.slice(split+1);
const opt=n=>{const i=a.indexOf('--'+n);return i<0?undefined:a[i+1];};
const runner=path.resolve(opt('runner')),{run}=require(path.join(runner,'run.cjs'));
const arena=require(path.join(runner,'arena.cjs')),fixed=arena.prepare;
// --set random plays new, unpublished games, to see that nothing only fits the official set. Such a score is not an official one.
if(opt('set')==='random')arena.prepare=async(page,url,id)=>{
  const r=await fixed(page,url,id);
  if(id==='cups')await page.run(`(()=>{document.querySelector('#btnSettings').click();document.querySelector('#segSeed [data-v=random]').click();document.querySelector('#btnCloseSettings').click();if(L.seedMode!=='random')throw Error('set')})()`);
  else{await page.run(`(()=>{document.querySelector('#choose').click();document.querySelector('#seedMode [data-value=random]').click();document.querySelector('#save').click()})()`);
    const s=await page.run(`document.querySelector('#entrySum').textContent`);if(!/Random set/.test(s))throw Error('Not a random set: '+s);}
  return {...r,settings:r.settings.replace('Official','Random')};
};
const wait=ms=>new Promise(r=>setTimeout(r,ms));
const KIND={button:'Button',link:'Hyperlink',image:'Image',img:'Image',StaticText:'Text',heading:'Text',checkbox:'CheckBox',radio:'RadioButton',tab:'TabItem',textbox:'Edit',listitem:'ListItem'};

async function controls(page){
  const {nodes}=await page.send('Accessibility.getFullAXTree'),v=await page.run('({w:innerWidth,h:innerHeight})');
  const out=await Promise.all(nodes.filter(n=>!n.ignored&&KIND[n.role?.value]&&n.backendDOMNodeId).map(async n=>{
    try{const q=(await page.send('DOM.getBoxModel',{backendNodeId:n.backendDOMNodeId})).model.border,x=Math.min(q[0],q[6]),y=Math.min(q[1],q[3]);
      const w=Math.max(q[2],q[4])-x,h=Math.max(q[5],q[7])-y;if(w<2||h<2||x>=v.w||y>=v.h||x+w<=0||y+h<=0)return null;
      return {kind:KIND[n.role.value],name:n.name?.value||'',x:Math.round(x),y:Math.round(y),w:Math.round(w),h:Math.round(h),enabled:!n.properties?.some(p=>p.name==='disabled'&&p.value.value)};
    }catch{return null;}}));
  return out.filter(Boolean);
}
(async()=>{
  const n=20+process.pid%4000,env={...process.env,DISPLAY:':'+n,PULSE_SINK:'live'+n};// A browser with a home folder of its own still has to find the sound server.
  env.PULSE_SERVER=/Server String: (.+)/.exec(execFileSync('pactl',['info']).toString())[1];if(env.PULSE_SERVER.startsWith('/'))env.PULSE_SERVER='unix:'+env.PULSE_SERVER;Object.assign(process.env,env);
  const x=spawn('Xvfb',[env.DISPLAY,'-screen','0','1600x1200x24','-nolisten','tcp'],{stdio:'ignore'});
  let sink,server,child;
  try{
    for(let i=0;i<100&&!fs.existsSync('/tmp/.X11-unix/X'+n);i++)await wait(50);
    sink=execFileSync('pactl',['load-module','module-null-sink','sink_name=live'+n,'rate=48000']).toString().trim();
    const out=path.resolve(opt('out'));
    const r=await run({id:opt('task'),dir:path.resolve(opt('arena')),out,esc:false,count:0,say:s=>{if(/^Score|^No score|^Stopped|never/.test(s))console.log(s);},
      meta:{godview:opt('godview')||null,model:'live mode, cloud bench',told:'cloud, no person',help:'none',set:opt('set')||'official'},
      onReady:async({page,url})=>{
        try{
          await page.send('DOM.enable');await page.send('DOM.getDocument');
          server=http.createServer((q,s)=>controls(page).then(c=>s.end(JSON.stringify(c)),()=>s.end('[]')));
          await new Promise(r=>server.listen(0,'127.0.0.1',r));
          const at=await page.run('({x:screenX,y:screenY+outerHeight-innerHeight,w:innerWidth,h:innerHeight})');
          const log=fs.openSync(path.join(out,`live-${opt('task')}-${Date.now()}.txt`),'w');
          child=spawn('dotnet',[path.join(__dirname,'bin/Release/net10.0/bench.dll'),`${at.x},${at.y},${at.w},${at.h}`,`http://127.0.0.1:${server.address().port}/`,`live${n}.monitor`,url,...rest],{env,stdio:['ignore',log,log]});
          child.on('exit',c=>{if(c)console.log('live mode ended with '+c);});
        }catch(e){console.log(e);}
      }});
    if(r.outcome==='finished')console.log(r.task,r.score,JSON.stringify(r.rounds.map(x=>x.score)),r.rounds.map(x=>JSON.stringify(x.metrics||'')).join(' '));
  }finally{child?.kill();server?.close();server?.closeAllConnections();if(sink)try{execFileSync('pactl',['unload-module',sink]);}catch{}x.kill();}
  process.exit(0);
})().catch(e=>{console.error(e);process.exit(1);});
