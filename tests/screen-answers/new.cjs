// The new way. Godview's own ScreenNotes and ScreenQuestion decide everything; this only carries the requests.
const {spawn,execFileSync}=require('child_process'),path=require('path'),fs=require('fs'),os=require('os');
const app=spawn('dotnet',[path.join(__dirname,'bin/Release/net10.0/ScreenAnswers.dll'),'--serve'],{stdio:['pipe','pipe','inherit']});
let rest='',waiting=[];
app.stdout.on('data',d=>{rest+=d;const l=rest.split('\n');rest=l.pop();for(const x of l)waiting.shift()(JSON.parse(x));});
const tell=o=>new Promise(r=>{waiting.push(r);app.stdin.write(JSON.stringify(o)+'\n');});
function cut(picture,[l,t,r,b]){
  const from=path.join(os.tmpdir(),'cut-in.jpg'),to=path.join(os.tmpdir(),'cut-out.jpg');
  fs.writeFileSync(from,Buffer.from(picture.split(',')[1],'base64'));
  const grow=Math.max(r-l,b-t)<480?'200%':'100%';
  execFileSync('convert',[from,'-crop',`${r-l}x${b-t}+${l}+${t}`,'+repage','-resize',grow,'-quality','88',to]);
  return 'data:image/jpeg;base64,'+fs.readFileSync(to).toString('base64');
}
module.exports=async(c,{ask,picture})=>{
  const steps=[];let step=await tell({case:c}),used='no model';
  while(step.do==='ask'){
    const crop=step.crop;used=crop?(used==='text'?'text, then picture':'picture'):'text';
    const content=crop?[{type:'image_url',image_url:{url:cut(picture(false),crop)}},{type:'text',text:step.prompt}]:step.prompt;
    const r=await ask({id_slot:3,temperature:0,max_tokens:300,...(step.grammar?{grammar:step.grammar}:{}),messages:[{role:'system',content:step.system},{role:'user',content}],
      firstWord:step.grammar?t=>/(?:^|\n)(?:answer|none)\|\s*\S+\s/.test(t)||/(?:^|\n)(look|other|none)\|/.test(t):t=>/\S+\s/.test(t)});
    steps.push({step:crop?'picture':'text',...r.timing});
    step=await tell({text:r.text,picture:!!crop});
  }
  return {text:step.text||'',kind:step.do,used:step.do==='other'?used+' (left to the normal way)':used,unseen:step.unseen,about:step.about,steps};
};
