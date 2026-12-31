// Quick reactions with a real Chrome on a virtual display. Linux only, never a person's PC.
//   node react.cjs button|gray|price|ad|color|find|game|dino [how many seconds]
// The part of GODVIEW gets the picture, the controls a browser tells Windows about, and where the keyboard is. The page counts for itself.
const http=require('http'),fs=require('fs'),path=require('path'),os=require('os'),{spawn}=require('child_process');
const wait=ms=>new Promise(r=>setTimeout(r,ms)),what=process.argv[2],seconds=+(process.argv[3]||45);
const KIND={button:'Button',link:'Hyperlink',image:'Image',img:'Image',StaticText:'Text',heading:'Text',checkbox:'CheckBox',textbox:'Edit',listitem:'ListItem'};
const say={button:'click Continue whenever it appears',gray:'click Next as soon as it lights up',price:'click Continue as soon as it appears',ad:'skip the ads whenever they come up',color:'click every time it turns green',find:'keep scrolling until you see running shoes',game:'press jump when the block comes',dino:'press jump when the cactus comes'};
const told=[];
(async()=>{
  const n=30+process.pid%4000,env={...process.env,DISPLAY:':'+n},home=fs.mkdtempSync(path.join(os.tmpdir(),'react-')),x=spawn('Xvfb',[env.DISPLAY,'-screen','0','1280x900x24','-nolisten','tcp'],{stdio:'ignore'});let chrome,child,site,ask;
  try{
    for(let i=0;i<100&&!fs.existsSync('/tmp/.X11-unix/X'+n);i++)await wait(50);
    site=http.createServer((q,s)=>{if(q.method==='POST'){let b='';q.on('data',d=>b+=d);q.on('end',()=>{told.push(b);s.end();});return;}s.setHeader('content-type','text/html');fs.createReadStream(path.join(__dirname,'../practice.html')).pipe(s);});await new Promise(r=>site.listen(0,'127.0.0.1',r));
    const url=what==='dino'?'about:blank':`http://127.0.0.1:${site.address().port}/#${what}`;
    chrome=spawn('google-chrome',['--no-first-run','--no-default-browser-check','--no-sandbox','--force-renderer-accessibility','--remote-debugging-port=0','--user-data-dir='+home,'--window-size=1200,860','--window-position=0,0',url],{env,stdio:'ignore'});
    const file=path.join(home,'DevToolsActivePort');for(let i=0;i<200&&!fs.existsSync(file);i++)await wait(100);await wait(500);
    const port=fs.readFileSync(file,'utf8').split('\n')[0];let tab;for(let i=0;i<50&&!tab;i++){tab=(await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find(t=>t.type==='page');await wait(100);}
    const ws=new WebSocket(tab.webSocketDebuggerUrl);await new Promise(r=>ws.onopen=r);let id=0;const open=new Map();ws.onmessage=m=>{const d=JSON.parse(m.data);open.get(d.id)?.(d);open.delete(d.id);};
    const send=(method,params={})=>new Promise((ok,no)=>{const i=++id;open.set(i,d=>d.error?no(Error(d.error.message)):ok(d.result));ws.send(JSON.stringify({id:i,method,params}));});
    const run=async e=>(await send('Runtime.evaluate',{expression:e,returnByValue:true})).result.value;
    if(what==='dino'){await send('Page.navigate',{url:'chrome://dino'}).catch(()=>{});}
    await wait(1500);await send('DOM.enable');await send('DOM.getDocument');
    const controls=async()=>{const {nodes}=await send('Accessibility.getFullAXTree'),v=await run('({w:innerWidth,h:innerHeight})');return (await Promise.all(nodes.filter(n=>!n.ignored&&KIND[n.role?.value]&&n.backendDOMNodeId).map(async n=>{try{const q=(await send('DOM.getContentQuads',{backendNodeId:n.backendDOMNodeId})).quads[0],x=q[0],y=q[1],w=q[4]-x,h=q[5]-y;
      if(w<2||h<2||x>=v.w||y>=v.h||x+w<=0||y+h<=0)return null;return {kind:KIND[n.role.value],name:n.name?.value||'',x:Math.round(x),y:Math.round(y),w:Math.round(w),h:Math.round(h),enabled:!n.properties?.some(p=>p.name==='disabled'&&p.value.value)};}catch{return null;}}))).filter(Boolean);};
    ask=http.createServer(async(q,s)=>{try{
      if(q.url==='/focus')return s.end(await run(`(e=>!e||e===document.body?'Document':e.tagName==='INPUT'?'Edit':e.tagName==='BUTTON'?'Button':'Document')(document.activeElement)`));
      if(q.url.startsWith('/scroll/'))return s.end(await run(`(()=>{const y=scrollY;scrollBy(0,${parseInt(q.url.slice(8))});return scrollY===y?'0':'1'})()`));
      s.end(JSON.stringify(await controls()));}catch(e){s.end('[]');}});await new Promise(r=>ask.listen(0,'127.0.0.1',r));
    const at=await run('({x:screenX,y:screenY+outerHeight-innerHeight,w:innerWidth,h:innerHeight})');
    // The mouse is somewhere in the page and the keyboard belongs to it.
    await send('Page.bringToFront');await wait(300);
    const log=[];child=spawn('dotnet',[path.join(__dirname,'bin/Release/net10.0/bench.dll'),'react',`${at.x},${at.y},${at.w},${at.h}`,`http://127.0.0.1:${ask.address().port}/`,String(seconds),say[what]],{env});
    child.stdout.on('data',d=>log.push(d));child.stderr.on('data',d=>log.push(d));await new Promise(r=>child.on('exit',r));
    const text=log.join('');fs.writeFileSync(`/tmp/react-${what}-${n}.txt`,text);console.log(what+': '+(/^END .*$/m.exec(text)?.[0]||text.slice(-600)));
    if(what==='dino')console.log('  the game says: '+await run(`(r=>JSON.stringify({x:r.horizonLine&&r.tRex?.xPos,w:r.tRex?.config?.width,distance:Math.round((r.distanceRan||0)*.025),speed:r.currentSpeed,crashed:r.crashed}))(window.runner||window.Runner?.instance_||Runner.getInstance())`));
    else if(what==='find')console.log('  the page says: '+told.at(-1));
    else if(what==='game')console.log(`  the page says: ${told.filter(t=>t==='passed').length} blocks came, hit ${told.filter(t=>t==='hit').length}`);
    else{const bad=told.filter(t=>t.startsWith('wrong')),ms=told.filter(t=>t.startsWith('right')).map(t=>+t.split(' ')[1]).sort((a,b)=>a-b);
      console.log(`  the page says: right ${ms.length}, middle ${ms[ms.length>>1]} ms, longest ${ms.at(-1)} ms, WRONG ${bad.length} ${bad.join(' / ')}; came: ${await run('came')}`);}
  }finally{child?.kill();chrome?.kill();site?.close();ask?.close();x.kill();await wait(300);try{fs.rmSync(home,{recursive:true,force:true});}catch{}}
  process.exit(0);
})().catch(e=>{console.error(e);process.exit(1);});
