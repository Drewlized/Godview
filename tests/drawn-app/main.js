// A made-up app that draws everything as one picture, and takes typed text in a box outside the page,
// in the shape of Google Docs. Contains no real content and talks to this computer only.
const {app,BrowserWindow}=require('electron'),http=require('http'),fs=require('fs'),path=require('path')
const out=process.env.APP_TRIAL_OUT,say=t=>fs.appendFileSync(path.join(out,'drawn.log'),t+'\n')
app.setPath('userData',path.join(out,'data'))
const page=`<!doctype html><meta charset=utf-8><title>Drawn page</title><style>body{margin:0;overflow:hidden}canvas{display:block}#keys,#secret{position:absolute;left:-9000px;top:20px;width:1px;height:1px}</style>
<canvas id=c width=900 height=560></canvas><div id=keys contenteditable aria-label="Page text"></div><input id=secret type=password><script>
const say=t=>fetch('/say?'+encodeURIComponent(t)),g=c.getContext('2d');let mixes=0,text='',deaf=false
const buttons=[['Shuffle',40,40],['Broken',240,40],['Delete',440,40]]
function draw(){g.fillStyle='#fff';g.fillRect(0,0,900,560);g.font='22px Segoe UI'
 for(const [t,x,y] of buttons){g.fillStyle='#dde6f5';g.fillRect(x,y,150,44);g.fillStyle='#111';g.fillText(t,x+28,y+30)}
 g.strokeStyle='#111';g.lineWidth=3;g.beginPath();g.arc(720,62,13,0,7);g.stroke()
 g.lineWidth=1;g.strokeStyle='#888';g.strokeRect(40.5,480.5,420,40)
 g.fillStyle='#111';for(let i=0;i<mixes;i++)g.fillText('Mixed list number '+(i+1),40,150+i*34)
 g.font='26px Segoe UI';g.fillText(text,40,420)}
c.onmousedown=e=>{e.preventDefault();const b=buttons.find(([,x,y])=>e.offsetX>=x&&e.offsetX<x+150&&e.offsetY>=y&&e.offsetY<y+44)
 say('press '+(b?b[0]:'nothing'));if(b&&b[0]=='Shuffle'){mixes++;draw()}}
keys.oninput=()=>{say('text '+keys.textContent.length);if(!deaf){text=keys.textContent;draw()}}
secret.oninput=()=>say('secret')
setInterval(async()=>{const o=await(await fetch('/order')).text();if(o=='deaf'){deaf=true;keys.textContent='';keys.focus()}if(o=='secret')secret.focus();if(o=='keys')keys.focus();if(o)say('did '+o)},100)
draw();keys.focus()</script>`
const server=http.createServer((q,r)=>{
  if(q.url.startsWith('/say?')){say(decodeURIComponent(q.url.slice(5)));return r.end()}
  if(q.url==='/order'){const f=path.join(out,'order');let t='';if(fs.existsSync(f)){t=fs.readFileSync(f,'utf8').trim();fs.unlinkSync(f)}return r.end(t)}
  r.setHeader('content-type','text/html');r.end(page)})
app.whenReady().then(()=>server.listen(0,'127.0.0.1',()=>{
  const w=new BrowserWindow({width:920,height:620,x:30,y:30,autoHideMenuBar:true});w.loadURL('http://127.0.0.1:'+server.address().port+'/')}))
