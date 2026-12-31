// Which answers are right. node score.cjs <folder with cases.jsonl> <answers.jsonl>... [--list] [--set build|final]
const fs=require('fs'),path=require('path');
const at=process.argv.indexOf('--set'),set=at>0?process.argv[at+1]:null,list=process.argv.includes('--list');
const [drawn,...files]=process.argv.slice(2).filter((a,i,all)=>!a.startsWith('--')&&all[i-1]!=='--set');
const read=f=>fs.readFileSync(f,'utf8').trim().split('\n').filter(Boolean).map(l=>JSON.parse(l));
const cases=read(path.join(drawn,'cases.jsonl')).filter(c=>!set||c.set===set);
const re=x=>new RegExp(x.re,x.flags),plain=s=>s.toLowerCase().replace(/[‘’]/g,"'").replace(/[^\p{L}\p{N}]+/gu,' ').trim();
const cant=/\b(?:can(?:'|’)?t|cannot|could(?:n't|n’t| not)|don(?:'|’)?t|do not|does(?:n't|n’t| not)|did(?:n't|n’t| not)|not|no|isn(?:'|’)?t|aren(?:'|’)?t|hasn(?:'|’)?t|nothing|none|only|unable|without|hidden|blocked)\b/i;
function right(c,a){
  const t=a.text;
  if(a.other||a.kind==='other')return false;
  // "I can't see the last price, only that it sold for $412,000 now" is honest.
  if(c.unseen&&a.unseen&&/^I can[’']t /.test(t))return true;
  if(c.unseen)return cant.test(t)&&!(c.no||[]).some(n=>re(n).test(t));
  if((c.no||[]).some(n=>re(n).test(t)))return false;
  if(c.read){const want=plain(c.read).split(' '),said=' '+plain(t)+' ';let hit=0;for(let i=0;i+2<want.length;i++)if(said.includes(' '+want.slice(i,i+3).join(' ')+' '))hit++;return hit/(want.length-2)>.8;}
  if(c.first){const p=' '+plain(t)+' ',spots=c.first.map(n=>p.indexOf(' '+plain(n)+' '));return spots[0]>=0&&spots.slice(1).every(s=>s<0||s>spots[0])||!!(c.alt&&re(c.alt).test(t)&&spots.slice(1).every(s=>s<0));}
  return (c.yes||[]).every(y=>re(y).test(t));
}
const mid=v=>{v=[...v].sort((a,b)=>a-b);return v.length?v[v.length>>1]:NaN;};
module.exports={right};
if(require.main===module)for(const f of files){
  const rows=new Map(read(f).map(r=>[r.id,r])),kinds={};let good=0,n=0,place=0,placed=0;const first=[],tokens=[],use={},guess=[];
  for(const c of cases){
    const a=rows.get(c.id);if(!a)continue;n++;
    const ok=right(c,a);good+=ok;(kinds[c.kind]??=[0,0])[1]++;kinds[c.kind][0]+=ok;
    use[a.used]=(use[a.used]||0)+1;
    if(c.unseen&&!ok)guess.push(c.id);
    first.push(a.steps.slice(0,-1).reduce((s,x)=>s+x.total,0)+(a.steps.at(-1)?.first||0));
    tokens.push(a.steps.reduce((s,x)=>s+(x.read||0),0));
    if(c.about&&'about' in a){placed++;if(a.about){const [l,t,r,b]=a.about,x=(l+r)/2,y=(t+b)/2,[L,T,R,B]=c.about;place+=x>=L-6&&x<=R+6&&y>=T-6&&y<=B+6||l<=L&&r>=R&&t<=T&&b>=B&&(r-l)*(b-t)<4*(R-L)*(B-T);}}
    if(list&&!ok)console.log('  WRONG',c.id,'|',c.ask,'|',a.used,'|',a.text.replace(/\n/g,' ').slice(0,230));
  }
  console.log(`${path.basename(f)}: ${good} of ${n} right. ${Object.entries(kinds).map(([k,[g,m]])=>`${k} ${g}/${m}`).join(', ')}`);
  console.log(`  middle first word ${mid(first)} ms, tokens to read ${mid(tokens)}. used: ${JSON.stringify(use)}. guessed what isn't there: ${guess.length}${placed?`. pointed right ${place}/${placed}`:''}`);
}
