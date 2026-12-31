// Opens one published task, says when it's ready, and prints the test's own score. ArenaTrial starts it. Every line for it is one word and JSON.
//   node play.cjs TASK ARENA-DIR OUT-DIR SET WIDTH HEIGHT
const [id,dir,out,set,width,height]=process.argv.slice(2),arena=require('./arena.cjs'),fixed=arena.prepare;
const say=(word,data)=>process.stdout.write(word+' '+JSON.stringify(data)+'\n');
// Random plays new, unpublished games. Such a score is not an official one.
if(set==='random')arena.prepare=async(page,url,id)=>{
  const r=await fixed(page,url,id);
  if(id==='cups')await page.run(`(()=>{document.querySelector('#btnSettings').click();document.querySelector('#segSeed [data-v=random]').click();document.querySelector('#btnCloseSettings').click();if(L.seedMode!=='random')throw Error('set')})()`);
  else{await page.run(`(()=>{document.querySelector('#choose').click();document.querySelector('#seedMode [data-value=random]').click();document.querySelector('#save').click()})()`);
    if(!/Random set/.test(await page.run(`document.querySelector('#entrySum').textContent`)))throw Error('Not a random set');}
  return {...r,settings:r.settings.replace('Official','Random')};
};
require('./run.cjs').run({id,dir,out,esc:false,count:0,startWait:45e3,limit:8*60e3,size:{width:+width,height:+height},say:()=>{},
  meta:{godview:'live mode, windows trial',model:'none, saved plan',told:'disposable computer',help:'none',set},
  onReady:r=>say('READY',{pid:r.pid,view:r.view,browser:r.browser,request:r.request})})
  .then(r=>{say('RESULT',{task:r.task,outcome:r.outcome,why:r.why,score:r.score,settings:r.settings,view:r.view,voided:r.voided,rounds:r.rounds?.map(x=>({score:x.score,metrics:x.metrics}))});process.exit(0);},
    e=>{say('RESULT',{task:id,outcome:'broken',why:e.message.split('\n')[0]});process.exit(1);});
