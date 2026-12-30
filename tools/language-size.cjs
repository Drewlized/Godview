// Count tracked application source bytes and lines by extension. This is not runtime usage.
const fs=require('fs'), path=require('path'), cp=require('child_process');
const root=path.resolve(__dirname,'..');
const names={'.cs':'C#','.xaml':'XAML','.cpp':'C++','.h':'C/C++ headers','.c':'C',
  '.py':'Python','.js':'JavaScript','.ts':'TypeScript','.ps1':'PowerShell','.rs':'Rust','.swift':'Swift'};
const files=cp.execFileSync('git',['ls-tree','-r','--name-only','-z','HEAD','--','src'],{cwd:root,encoding:'utf8'}).split('\0').filter(Boolean);
const groups={};
for(const file of files){
  const language=names[path.extname(file).toLowerCase()];
  if(!language)continue;
  const buf=cp.execFileSync('git',['show','HEAD:'+file],{cwd:root});
  const lines=buf.length?buf.toString('utf8').split('\n').length-(buf[buf.length-1]===10?1:0):0;
  const g=groups[language]??={files:0,bytes:0,lines:0};
  g.files++;g.bytes+=buf.length;g.lines+=lines;
}
const total=Object.values(groups).reduce((n,g)=>n+g.bytes,0);
const revision=cp.execFileSync('git',['rev-parse','HEAD'],{cwd:root,encoding:'utf8'}).trim();
console.log(JSON.stringify({revision,scope:'committed src files by extension, Git blob bytes',total_bytes:total,
  languages:Object.entries(groups).sort((a,b)=>b[1].bytes-a[1].bytes)
    .map(([language,g])=>({language,...g,byte_percent:total?+(100*g.bytes/total).toFixed(2):0}))},null,2));
