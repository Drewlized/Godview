// Shows each made-up screen in a real Chrome window and lets GODVIEW read it.
//   node windows.cjs <reader.exe> [id...]     prints one line of JSON for each screen, after "@S "
const {spawn}=require('child_process'),readline=require('readline');
const {cases,html}=require('./screens.cjs'),chrome=require('./chrome.cjs');
const W=1280,H=800;
(async()=>{
  const only=process.argv.slice(3),{page,product,close}=await chrome.open({shown:[W+16,H+40]});
  console.log(product);
  const reader=spawn(process.argv[2],[],{stdio:['pipe','pipe','inherit']}),lines=readline.createInterface({input:reader.stdout})[Symbol.asyncIterator]();
  try{
    const {windowId}=await page.send('Browser.getWindowForTarget');
    for(let i=0;i<2;i++){
      const [w,h,ow,oh]=await page.run('[innerWidth,innerHeight,outerWidth,outerHeight]');
      await page.send('Browser.setWindowBounds',{windowId,bounds:{left:0,top:0,width:ow+W-w,height:oh+H-h}});await chrome.wait(400);
    }
    console.log('page',await page.run('[innerWidth,innerHeight,devicePixelRatio]'));
    for(const c of cases){
      if(only.length&&!only.includes(c.id))continue;
      await page.html(html(c));
      const title=html(c).match(/<div class="title"><b>([^<]*)/)?.[1]||c.id;
      await page.run(`document.title=${JSON.stringify(c.id+' '+title.replace(/&lt;/g,'<').replace(/&gt;/g,'>').replace(/&quot;/g,'"').replace(/&amp;/g,'&'))}`);
      await chrome.wait(300);
      reader.stdin.write(`${c.id} ${c.id}\n`);
      const r=await Promise.race([lines.next(),chrome.wait(30000)]);
      if(!r||r.done){console.log('@S '+JSON.stringify({id:c.id,error:'no answer'}));break;}
      console.log('@S '+r.value);
    }
  }finally{reader.kill();await close();}
})().catch(e=>{console.error(e);process.exit(1);});
