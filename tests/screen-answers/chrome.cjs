// Drive a private headless Chrome or Edge over its debugging port. Node 22+, no packages.
// The browser uses a temporary profile that is deleted afterwards. It never touches a personal profile.
const fs=require('fs'),os=require('os'),path=require('path'),{spawn}=require('child_process');
const wait=ms=>new Promise(r=>setTimeout(r,ms));

function find(){
  if(process.env.PRACTICE_CHROME)return process.env.PRACTICE_CHROME;
  const roots=[process.env.ProgramFiles,process.env['ProgramFiles(x86)'],process.env.LOCALAPPDATA].filter(Boolean);
  const list=process.platform==='win32'
    ?roots.flatMap(r=>[path.join(r,'Google/Chrome/Application/chrome.exe'),path.join(r,'Microsoft/Edge/Application/msedge.exe')])
    :['/usr/bin/google-chrome','/usr/bin/chromium','/usr/bin/chromium-browser','/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'];
  const hit=list.find(p=>fs.existsSync(p));
  if(!hit)throw Error('Chrome or Edge was not found. Set PRACTICE_CHROME to its full path.');
  return hit;
}

class Page{
  constructor(ws){
    this.ws=ws;this.next=1;this.waiting=new Map();
    ws.onmessage=e=>{
      const m=JSON.parse(e.data),w=this.waiting.get(m.id);
      if(w){this.waiting.delete(m.id);m.error?w.no(Error(m.error.message)):w.ok(m.result);}
    };
    ws.onclose=()=>{for(const w of this.waiting.values())w.no(Error('The browser closed.'));};
  }
  send(method,params={}){
    const id=this.next++;
    return new Promise((ok,no)=>{this.waiting.set(id,{ok,no});this.ws.send(JSON.stringify({id,method,params}));});
  }
  async run(expression){
    const r=await this.send('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true});
    if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);
    return r.result.value;
  }
  async size(width,height,scale=1){await this.send('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:scale,mobile:false});}
  async html(text){
    const {frameTree}=await this.send('Page.getFrameTree');
    await this.send('Page.setDocumentContent',{frameId:frameTree.frame.id,html:text});
    await this.run('document.fonts.ready.then(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r))))');
  }
  async go(url){
    await this.send('Page.navigate',{url});
    for(let i=0;i<200;i++){
      try{if(await this.run(`location.href===${JSON.stringify(url)}&&document.readyState==='complete'`))return;}catch{}
      await wait(25);
    }
    throw Error('Page did not load: '+url);
  }
  async png(){return (await this.send('Page.captureScreenshot',{format:'png'})).data;}
  async click(x,y){
    await this.send('Input.dispatchMouseEvent',{type:'mouseMoved',x,y});
    await this.send('Input.dispatchMouseEvent',{type:'mousePressed',x,y,button:'left',clickCount:1});
    await this.send('Input.dispatchMouseEvent',{type:'mouseReleased',x,y,button:'left',clickCount:1});
  }
  async type(text){await this.send('Input.insertText',{text});}
}

// shown: the size of a visible window. Without it nothing is shown.
async function open({shown}={}){
  const dir=fs.mkdtempSync(path.join(os.tmpdir(),'godview-practice-'));
  const flags=[...(shown?[`--window-size=${shown}`,'--window-position=0,0']:['--headless=new']),'--remote-debugging-port=0','--user-data-dir='+dir,'--no-first-run','--no-default-browser-check',
    '--hide-scrollbars','--force-color-profile=srgb','--disable-lcd-text','--disable-extensions'];
  // Chrome refuses its own sandbox when started as root, which only happens in containers.
  if(process.getuid?.()===0)flags.push('--no-sandbox');
  const child=spawn(find(),[...flags,shown?'--app=about:blank':'about:blank'],{stdio:'ignore'});
  const close=async()=>{
    const gone=child.exitCode!==null?Promise.resolve():new Promise(r=>child.once('exit',r));
    child.kill();await Promise.race([gone,wait(5000)]);
    try{fs.rmSync(dir,{recursive:true,force:true,maxRetries:10,retryDelay:100});}catch{}
  };
  try{
    const portFile=path.join(dir,'DevToolsActivePort');
    let port='';
    for(let i=0;i<400&&!port;i++){
      if(child.exitCode!==null)throw Error('The browser exited early.');
      try{port=fs.readFileSync(portFile,'utf8').split('\n')[0];}catch{}
      if(!port)await wait(50);
    }
    if(!port)throw Error('The browser did not open its debugging port.');
    const tabs=await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
    const ws=new WebSocket(tabs.find(t=>t.type==='page').webSocketDebuggerUrl);
    await new Promise((ok,no)=>{ws.onopen=ok;ws.onerror=()=>no(Error('Could not connect to the browser.'));});
    const page=new Page(ws);
    await page.send('Page.enable');
    const {product}=await page.send('Browser.getVersion');
    return {page,product,close};
  }catch(e){await close();throw e;}
}
module.exports={open,wait};
