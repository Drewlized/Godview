// Open a separate Chrome or Edge window with a temporary profile and talk to it over its local debugging port.
// Node 22+, no packages. It never opens, reads or changes a personal browser profile.
const fs=require('fs'),os=require('os'),path=require('path'),{spawn}=require('child_process');
const wait=ms=>new Promise(r=>setTimeout(r,ms));

function find(){
  if(process.env.ARENA_BROWSER)return process.env.ARENA_BROWSER;
  const roots=[process.env.ProgramFiles,process.env['ProgramFiles(x86)'],process.env.LOCALAPPDATA].filter(Boolean);
  const list=process.platform==='win32'
    ?roots.flatMap(r=>[path.join(r,'Google/Chrome/Application/chrome.exe'),path.join(r,'Microsoft/Edge/Application/msedge.exe')])
    :['/usr/bin/google-chrome','/usr/bin/chromium'];
  const hit=list.find(p=>fs.existsSync(p));
  if(!hit)throw Error('Chrome or Edge was not found. Set ARENA_BROWSER to its full path.');
  return hit;
}

class Page{
  constructor(ws){
    this.ws=ws;this.next=1;this.waiting=new Map();this.closed=false;this.errors=[];this.outside=[];
    ws.onmessage=e=>{
      const m=JSON.parse(e.data),w=this.waiting.get(m.id);
      if(w){this.waiting.delete(m.id);m.error?w.no(Error(m.error.message)):w.ok(m.result);}
      if(m.method==='Runtime.exceptionThrown')this.errors.push(m.params.exceptionDetails.exception?.description||m.params.exceptionDetails.text);
      if(m.method==='Network.requestWillBeSent'&&/^(https?|wss?):/.test(m.params.request.url)&&!m.params.request.url.startsWith('http://127.0.0.1:'))this.outside.push(m.params.request.url);
    };
    ws.onclose=()=>{this.closed=true;for(const w of this.waiting.values())w.no(Error('The test window closed.'));this.waiting.clear();};
  }
  send(method,params={}){
    if(this.closed)return Promise.reject(Error('The test window closed.'));
    const id=this.next++;
    return new Promise((ok,no)=>{this.waiting.set(id,{ok,no});this.ws.send(JSON.stringify({id,method,params}));});
  }
  async run(expression){
    const r=await this.send('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true,userGesture:true});
    if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);
    return r.result.value;
  }
  async until(expression,ms=15000,what=expression){
    for(const end=Date.now()+ms;Date.now()<end;){try{const v=await this.run(expression);if(v)return v;}catch(e){if(this.closed)throw e;}await wait(60);}
    throw Error('Waited too long for '+what);
  }
  async mouse(type,x,y,buttons=0){await this.send('Input.dispatchMouseEvent',{type,x,y,button:type==='mouseMoved'&&!buttons?'none':'left',buttons,clickCount:type==='mouseMoved'?0:1});}
  async click(x,y){await this.mouse('mouseMoved',x,y);await this.mouse('mousePressed',x,y,1);await this.mouse('mouseReleased',x,y);}
}

// graphics: 'software' keeps the page off the graphics card. 'card' uses it, as a normal browser does.
async function open({headless=false,graphics='software',width=1280,height=800}={}){
  const dir=fs.mkdtempSync(path.join(os.tmpdir(),'godview-arena-'));
  const flags=['--remote-debugging-port=0','--user-data-dir='+dir,'--no-first-run','--no-default-browser-check','--disable-extensions','--disable-sync',
    '--disable-background-networking','--disable-component-update','--disable-default-apps','--disable-features=Translate,MediaRouter,OptimizationHints',
    // No name on the internet can be looked up from this window, so nothing can leave the computer.
    '--host-resolver-rules=MAP * ~NOTFOUND , EXCLUDE 127.0.0.1','--no-proxy-server',
    '--window-position=40,40',`--window-size=${width},${height}`];
  if(headless)flags.push('--headless=new','--autoplay-policy=no-user-gesture-required');
  if(graphics==='software')flags.push('--disable-gpu','--enable-unsafe-swiftshader');
  if(process.env.ARENA_NO_SANDBOX==='1'||process.getuid?.()===0)flags.push('--no-sandbox');
  const child=spawn(find(),[...flags,headless?'about:blank':'--app=about:blank'],{stdio:'ignore'});
  child.on('error',()=>{});
  let gone=false;const exited=new Promise(r=>child.once('exit',()=>{gone=true;r();}));
  let page;
  const close=async()=>{
    try{await Promise.race([page?.send('Browser.close'),wait(800)]);}catch{}
    await Promise.race([exited,wait(1500)]);
    if(!gone)child.kill('SIGKILL');
    await Promise.race([exited,wait(3000)]);
    try{fs.rmSync(dir,{recursive:true,force:true,maxRetries:10,retryDelay:150});}catch{}
  };
  try{
    let port='';
    for(let i=0;i<400&&!port;i++){
      try{port=fs.readFileSync(path.join(dir,'DevToolsActivePort'),'utf8').split('\n')[0];}catch{}
      if(!port){if(gone)throw Error('The browser closed while starting.');await wait(50);}
    }
    if(!port)throw Error('The browser did not start.');
    let tab;for(let i=0;i<60&&!tab;i++){tab=(await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(t=>t.type==='page');if(!tab)await wait(50);}
    const ws=new WebSocket(tab.webSocketDebuggerUrl);
    await new Promise((ok,no)=>{ws.onopen=ok;ws.onerror=()=>no(Error('Could not connect to the test window.'));});
    page=new Page(ws);
    for(const d of ['Page','Runtime','Network'])await page.send(d+'.enable');
    if(headless)await page.send('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:false});
    else{
      // Make the page itself 1280 x 800. The frame around it does not count.
      const {windowId}=await page.send('Browser.getWindowForTarget');
      for(let i=0;i<3;i++){
        const s=await page.run('({w:innerWidth,h:innerHeight})'),{bounds}=await page.send('Browser.getWindowBounds',{windowId});
        if(s.w===width&&s.h===height)break;
        await page.send('Browser.setWindowBounds',{windowId,bounds:{width:bounds.width+width-s.w,height:bounds.height+height-s.h}});await wait(250);
      }
    }
    const {product}=await page.send('Browser.getVersion');
    return {page,product,close,pid:child.pid,exited};
  }catch(e){await close();throw e;}
}
module.exports={open,wait};
