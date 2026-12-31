// Shows each made-up screen in a real Chrome window and lets GODVIEW read it.
//   SCREENS=asked shows the questions about whole windows instead (asked, final and second).
//   node windows.cjs <reader.exe> [id...]     prints one line of JSON for each screen, after "@S "
const {spawn}=require('child_process'),readline=require('readline');
const {cases:made,html:frame}=require('./screens.cjs'),chrome=require('./chrome.cjs');
const whole=process.env.SCREENS==='asked';
const cases=whole?[...require('./asked.cjs').cases,...require('./final.cjs'),...require('./second.cjs')].flatMap(c=>c.earlier?[{...c,id:c.id+'-before',html:c.earlier},c]:[c]):made;
// A whole page of its own brings its own look.
const html=c=>/<html|<!doctype/i.test(c.html)?c.html:frame(c);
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
      const title=c.title||html(c).match(/<div class="title"><b>([^<]*)/)?.[1]||c.id;
      await page.run(`document.title=${JSON.stringify(c.id+' '+title.replace(/&lt;/g,'<').replace(/&gt;/g,'>').replace(/&quot;/g,'"').replace(/&amp;/g,'&'))}`);
      await chrome.wait(300);
      reader.stdin.write(`${c.id} ${c.id}\n`);
      const r=await Promise.race([lines.next(),chrome.wait(30000)]);
      if(!r||r.done){console.log('@S '+JSON.stringify({id:c.id,error:'no answer'}));break;}
      console.log('@S '+r.value);
    }
    // "Show password" turns the box into an ordinary one. What is in it must stay out all the same.
    const made='Kestrel-4711-Pebble';
    for(const [id,box] of [
      ['hidden-password','<label for=a>Password</label><br><input id=a type=password>'],
      ['shown-password','<label for=a>Password</label><br><input id=a type=text>'],
      ['shown-placeholder','<input id=a type=text placeholder="Enter your password">'],
      ['shown-pin','<label for=a>PIN</label><br><input id=a type=text>'],
      ['no-name-label-above','<div>Password</div><input id=a type=text>'],
      ['no-name-at-all','<input id=a type=text>'],
      ['ordinary-box','<label for=a>City</label><br><input id=a type=text>']]){
      if(whole||only.length&&!only.includes(id))continue;
      await page.html(`<body style="font:24px sans-serif;margin:60px"><h1>Sign in to Alder Notes</h1><p>Use the account from your invitation letter.</p>${box}<p><button>Continue</button></p></body>`);
      await page.run(`document.title=${JSON.stringify(id)};document.querySelector('#a').value=${JSON.stringify(made)};0`);
      await chrome.wait(300);
      reader.stdin.write(`${id} ${id}\n`);
      const r=await Promise.race([lines.next(),chrome.wait(30000)]);
      if(!r||r.done){console.log('@P FAIL '+id+' no answer');process.exitCode=1;break;}
      const o=JSON.parse(r.value),seen=/kestrel|4711|pebble/i.test(r.value),good=!o.error&&o.words.length>0&&seen===(id==='ordinary-box');
      console.log(`@P ${good?'PASS':'FAIL'} ${id}: ${o.error||(seen?'the text was read':'the text stayed out')}`);
      if(!good)process.exitCode=1;
    }
  }finally{reader.kill();await close();}
})().catch(e=>{console.error(e);process.exit(1);});
