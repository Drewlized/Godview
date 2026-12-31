// Draws the made-up screens and saves what GODVIEW would have to work with: the picture, the controls that the
// browser reports to Windows' accessibility, and the words that a text reader finds in the picture.
//   node draw.cjs <folder> [id...]      needs Chrome or Edge and tesseract (a stand-in for Windows' own text reader)
const fs=require('fs'),path=require('path'),{execFileSync}=require('child_process');
const {html}=require('./screens.cjs'),{cases}=require({final:process.env.ITEMS,fresh:'./fresh.cjs',asked:'./asked.cjs'}[process.env.SCREENS]||'./screens.cjs'),chrome=require('./chrome.cjs');
const W=1280,H=800,out=path.resolve(process.argv[2]||'drawn'),only=process.argv.slice(3);
// Role names as Windows UI Automation gives them for the same elements.
const roles={button:'Button',link:'Hyperlink',checkbox:'CheckBox',switch:'Button',tab:'TabItem',textbox:'Edit',image:'Image',img:'Image',heading:'Text',StaticText:'Text',progressbar:'ProgressBar',
  row:'DataItem',alert:'Group',alertdialog:'Window',dialog:'Window',listitem:'ListItem',LabelText:'Text'};
async function controls(page){
  await page.send('DOM.getDocument',{depth:-1});
  const {nodes}=await page.send('Accessibility.getFullAXTree'),list=[];
  for(const n of nodes){
    if(n.ignored||!n.backendDOMNodeId)continue;
    const role=roles[n.role?.value],prop=k=>n.properties?.find(p=>p.name===k)?.value.value;
    if(!role)continue;
    const name=String(n.name?.value??'').trim(),value=String(n.value?.value??'').trim();
    if(role==='Text'&&n.role.value!=='StaticText')continue;
    let box;try{box=(await page.send('DOM.getContentQuads',{backendNodeId:n.backendDOMNodeId})).quads;}catch{continue;}
    if(!box?.length)continue;
    const xs=box.flatMap(q=>[q[0],q[2],q[4],q[6]]),ys=box.flatMap(q=>[q[1],q[3],q[5],q[7]]);
    const secret=!!(await page.send('DOM.describeNode',{backendNodeId:n.backendDOMNodeId})).node.attributes?.join('=').includes('type=password');
    const help=String(n.description?.value??'').trim();
    list.push({role,name,value:secret?'':value,help:help===name?'':help,secret,toggle:prop('checked')===undefined?null:String(prop('checked'))==='true',selected:prop('selected')===true,focused:prop('focused')===true,
      box:[Math.min(...xs),Math.min(...ys),Math.max(...xs),Math.max(...ys)].map(Math.round)});
  }
  return list;
}
function words(file){
  const rows=execFileSync('tesseract',[file,'-','--psm','11','--dpi','96','tsv'],{encoding:'utf8',stdio:['ignore','pipe','ignore']}).split('\n').slice(1).map(l=>l.split('\t'));
  return rows.filter(r=>r[0]==='5'&&+r[10]>30&&r[11]?.trim()).map(r=>({text:r[11].trim(),line:`${r[2]}.${r[3]}.${r[4]}`,box:[+r[6],+r[7],+r[6]+ +r[8],+r[7]+ +r[9]]}));
}
(async()=>{
  fs.mkdirSync(out,{recursive:true});
  const {page,close}=await chrome.open(),rows=[];
  try{
    await page.size(W,H,1);
    for(const [n,c] of cases.entries()){
      if(only.length&&!only.includes(c.id))continue;
      // A whole page of its own brings its own look.
      const whole=x=>/<html|<!doctype/i.test(x.html)?x.html:html(x);
      let before;
      if(c.earlier){
        await page.html(whole({...c,html:c.earlier}));
        const file=path.join(out,c.id+'-before.png');fs.writeFileSync(file,Buffer.from(await page.png(),'base64'));
        before={controls:await controls(page),words:words(file)};
      }
      await page.html(whole(c));
      const place=async at=>page.run(`(()=>{const at=${JSON.stringify(at)};const e=at[0]==='#'?document.querySelector(at):[...document.querySelectorAll('body *')].filter(x=>x.textContent.trim()===at).pop();const r=e.getBoundingClientRect();return [r.left,r.top,r.right,r.bottom].map(Math.round)})()`);
      const spot=c.pointer?await place(c.pointer):null;
      // Without something to point at, the mouse rests wherever it was last.
      const mouse=spot?[Math.round((spot[0]+Math.min(spot[2],spot[0]+300))/2),Math.round((spot[1]+spot[3])/2)]:[300+(n*197)%800,470+(n*83)%280];
      const png=path.join(out,c.id+'.png');fs.writeFileSync(png,Buffer.from(await page.png(),'base64'));
      const shot=async file=>fs.writeFileSync(path.join(out,file),Buffer.from((await page.send('Page.captureScreenshot',{format:'jpeg',quality:75})).data,'base64'));
      const tree=c.text==='ocr'?[]:await controls(page),seen=words(png);
      await shot(c.id+'.jpg');
      await page.run(`document.body.insertAdjacentHTML('beforeend','<svg style="position:absolute;inset:0;pointer-events:none" width="${W}" height="${H}"><g fill="none"><g stroke="rgb(8,10,18)" stroke-width="5"><circle cx="${mouse[0]}" cy="${mouse[1]}" r="17"/><path d="M${mouse[0]+12} ${mouse[1]-12}l22-22"/></g><g stroke="rgb(255,24,131)" stroke-width="3"><circle cx="${mouse[0]}" cy="${mouse[1]}" r="17"/><path d="M${mouse[0]+12} ${mouse[1]-12}l22-22"/></g></g></svg>')`);
      await shot(c.id+'-marked.jpg');
      const save=v=>v instanceof RegExp?{re:v.source,flags:v.flags}:v;
      rows.push({id:c.id,kind:c.kind,set:c.set,ask:c.ask,width:W,height:H,mouse,pointed:!!spot,about:c.at?await place(c.at):spot,before,title:c.title||cases[n].html.match(/<div class="title"><b>([^<]*)/)?.[1]||'',
        yes:c.yes?.map(save),no:c.no?.map(save),first:c.first,alt:c.alt&&save(c.alt),read:c.read,unseen:c.unseen,look:c.look,now:c.now,controls:tree,words:seen});
      process.stdout.write('.');
    }
  }finally{await close();}
  fs.writeFileSync(path.join(out,'cases.jsonl'),rows.map(r=>JSON.stringify(r)).join('\n')+'\n');
  console.log('\n'+rows.length+' screens');
})().catch(e=>{console.error(e);process.exit(1);});
