// A made-up app in the shape of Discord or Spotify: a web page in its own window, one copy at a
// time, and a tray where it hides. It contains no real names and talks to this computer only.
const {app,BrowserWindow}=require('electron'),http=require('http'),fs=require('fs'),path=require('path')
const role=path.basename(process.execPath,'.exe').toLowerCase(),out=process.env.APP_TRIAL_OUT
const say=line=>fs.appendFileSync(path.join(out,role+'.log'),line+'\n')
app.setPath('userData',path.join(out,'data-'+role))
if(!app.requestSingleInstanceLock()){say('second');app.quit()}
else{
  say('start '+path.basename(path.dirname(process.execPath)))
  let win
  app.on('second-instance',()=>{say('shown again');win?.show();win?.focus()})
  // Late: everything on the page arrives a moment after the window does, as in a slow start.
  const deep=(n,inner)=>n?`<div>${deep(n-1,inner)}</div>`:inner
  const page=`<!doctype html><meta charset=utf-8><title>${role}</title><style>body{font:16px sans-serif;margin:20px}button,input{font:16px sans-serif;margin:6px;padding:8px}</style><div id=app></div><script>
    const say=t=>fetch('/say?'+encodeURIComponent(t))
    setTimeout(()=>{app.innerHTML=${JSON.stringify(deep(40,'<h1>Made-up place</h1><button onclick="say(\'join\')">Join lounge</button><button onclick="say(\'play\')">Play mix</button><button onclick="say(\'gear\')"><svg width=20 height=20><circle cx=10 cy=10 r=8 /></svg></button><button><svg width=20 height=20><rect width=16 height=16 /></svg></button><input aria-label="Write a note" oninput="say(\'note \'+this.value.length)">'+Array.from({length:120},(_,i)=>`<p>Line ${i+1} <a href="#x${i}">Entry ${i+1}</a></p>`).join('')))}},350)
    ${role==='spotify'?"let n=0;setInterval(()=>document.title='Made-up Artist - Song '+(++n),1500)":''}
  </script>`
  const server=http.createServer((q,r)=>{
    if(q.url.startsWith('/say?')){say('page '+decodeURIComponent(q.url.slice(5)));r.end();return}
    r.setHeader('content-type','text/html');r.end(page)})
  app.whenReady().then(()=>server.listen(0,'127.0.0.1',()=>{
    win=new BrowserWindow({width:760,height:560,x:40,y:40,autoHideMenuBar:true})
    win.loadURL('http://127.0.0.1:'+server.address().port+'/')
    // The test asks for the tray through a file, so it sends no input for it.
    setInterval(()=>{const f=path.join(out,role+'.hide');if(fs.existsSync(f)){fs.unlinkSync(f);win.hide();say('hidden')}},100)
  }))
}
