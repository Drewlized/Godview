// Copies of the text boxes where people type most, for DictationTrial.cs. Nothing here comes from those sites. The
// boxes use the same kind of editor: Gmail a plain editable area, WhatsApp Web Lexical, Discord Slate, and Google Docs
// draws its text itself and takes the keys in a hidden frame that never holds the text.
import {createEditor as lexical,$getRoot,$createParagraphNode,$createTextNode,KEY_ENTER_COMMAND,COMMAND_PRIORITY_HIGH} from 'lexical';
import {registerPlainText} from '@lexical/plain-text';
import {registerHistory,createEmptyHistoryState} from '@lexical/history';
import {createEditor as slate,Transforms,Editor,Node} from 'slate';
import {withHistory} from 'slate-history';
import {Slate,Editable,withReact,ReactEditor} from 'slate-react';
import {createElement as h} from 'react';
import {createRoot} from 'react-dom/client';
const $=i=>document.getElementById(i);
let sent=0,n=0,now='gmail';
const boxes={};
{
  const e=$('gmail');
  boxes.gmail={text:()=>e.innerText.replace(/\n$/,''),set(t){e.innerHTML='';t.split('\n').forEach((l,i)=>{if(i)e.append(document.createElement('br'));e.append(l)});e.focus();const s=getSelection();s.selectAllChildren(e);s.collapseToEnd();}};
  e.addEventListener('input',tell);
}
{
  const e=$('whatsapp'),editor=lexical({namespace:'chat',onError:x=>{throw x}});
  editor.setRootElement(e);registerPlainText(editor);registerHistory(editor,createEmptyHistoryState(),300);
  editor.registerCommand(KEY_ENTER_COMMAND,k=>{if(k&&k.shiftKey)return false;k&&k.preventDefault();sent++;editor.update(()=>{$getRoot().clear().append($createParagraphNode())});return true},COMMAND_PRIORITY_HIGH);
  editor.registerUpdateListener(tell);
  boxes.whatsapp={text:()=>editor.read(()=>$getRoot().getTextContent()),set(t){editor.update(()=>{const p=$createParagraphNode();if(t)p.append($createTextNode(t));$getRoot().clear().append(p);p.selectEnd()});e.focus();setTimeout(()=>editor.update(()=>$getRoot().selectEnd()),30)}};
}
{
  const editor=withHistory(withReact(slate())),line=t=>({type:'line',children:[{text:t}]});
  const text=()=>editor.children.map(x=>Node.string(x)).join('\n');
  createRoot($('discord')).render(h(Slate,{editor,initialValue:[line('')],onChange:()=>tell()},h(Editable,{id:'discordbox',role:'textbox','aria-multiline':true,'aria-label':'Message #general',style:{border:'1px solid #888',minHeight:40,padding:6},
    onKeyDown:k=>{if(k.key!='Enter')return;k.preventDefault();if(k.shiftKey)editor.insertText('\n');else{sent++;clear('')}}})));
  const clear=t=>{Editor.withoutNormalizing(editor,()=>{while(editor.children.length)Transforms.removeNodes(editor,{at:[0]});Transforms.insertNodes(editor,line(t),{at:[0]})});Transforms.select(editor,Editor.end(editor,[]))};
  boxes.discord={text,set(t){clear(t);ReactEditor.focus(editor)}};
}
{
  const f=$('docs'),d=f.contentDocument;d.open();d.write('<!doctype html><body><div id=t contenteditable=true role=textbox aria-multiline=true aria-label="Document content" style="outline:none;white-space:pre">\u200b</div>');d.close();
  const t=d.getElementById('t'),c=$('paper').getContext('2d');let s='',at=0;
  const draw=()=>{c.clearRect(0,0,880,130);c.font='15px sans-serif';s.split('\n').flatMap(l=>l.match(/.{1,110}/g)||['']).slice(-6).forEach((l,i)=>c.fillText(l,6,20+i*20));tell()};
  const put=x=>{ // Docs turns straight marks into curly ones and three dots into one letter.
    if(x=='"')x=/[\s(]$|^$/.test(s.slice(0,at))?'“':'”';if(x=="'")x=/[\s(]$|^$/.test(s.slice(0,at))?'‘':'’';
    s=s.slice(0,at)+x+s.slice(at);at+=x.length;if(s.slice(at-3,at)=='...'){s=s.slice(0,at-3)+'…'+s.slice(at);at-=2}draw()};
  const empty=()=>{t.textContent='\u200b';const g=d.getSelection();g.selectAllChildren(t);g.collapseToEnd()};
  t.addEventListener('keydown',k=>{if(keys(k))return;
    if(k.key=='Backspace'){k.preventDefault();if(at){s=s.slice(0,at-1)+s.slice(at);at--;draw()}}
    else if(k.key=='Enter'){k.preventDefault();put('\n')}
    else if(k.key=='ArrowRight'){k.preventDefault();at=Math.min(s.length,at+1)}else if(k.key=='End'){k.preventDefault();at=s.length}});
  t.addEventListener('beforeinput',e=>{e.preventDefault();if(e.data)for(const x of e.data)put(x);empty()});
  boxes.docs={text:()=>s,set(x){s=x;at=x.length;f.contentWindow.focus();t.focus();empty();draw()}};
}
function tell(){try{document.title='dictation-trial '+n+' '+sent+' '+btoa(unescape(encodeURIComponent(boxes[now].text().replace(/\u00a0/g,' ').replace(/[\u200b\ufeff]/g,'')))).slice(0,2400)+' end'}catch(x){}}
function keys(k){
  const b={F6:['gmail',''],F7:['whatsapp',''],F8:['discord',''],F9:['docs',''],F2:['gmail',1],F4:['whatsapp',1],F10:['discord',1],F1:['docs',1]}[k.key];if(!b)return false;
  k.preventDefault();n++;now=b[0];boxes[now].set(b[1]?'Dear Anna,':'');setTimeout(tell,60);return true;
}
addEventListener('keydown',keys);addEventListener('load',()=>setTimeout(tell,100));
window.trial={boxes,sent:()=>sent};
