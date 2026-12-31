// Run the actual catalog and recorder functions from the offline page.
const assert = require('node:assert/strict');
const vm = require('node:vm');
const html = require('node:fs').readFileSync(__dirname + '/cards.html','utf8');
const js = html.split('<script>')[1].split('</script>')[0];
new vm.Script(js);
const {catalog,record} = vm.runInNewContext(js.slice(js.indexOf('const cards='), js.indexOf('function render'))+';({catalog,record})');
const names = [...html.matchAll(/<option>([^<]+)<\/option>/g)].slice(2).map(m=>m[1]);
assert.equal(names.length,6);
if(process.argv.includes("--rows")){
 process.stdout.write(JSON.stringify(names.flatMap((_,i)=>catalog(i))));

 return;
}
for(const [i,name] of names.entries()){
 const rows=catalog(i);
 assert.equal(new Set(rows.map(r=>r[0])).size,rows.length);
 const titles=rows.filter(r=>r[1]==='Blue Hour');
 const exact=titles.filter(r=>r[2]==='Reef Studio');
 assert.deepEqual(Array.from(exact,r=>r[0]),[1,3].includes(i)?[]:['reef']);
 assert.equal(titles.length,[2,1,2,2,3,2][i]);
 assert.equal(titles[0][0],i===4?'ad':'ridge');
 if(i===2) assert.equal(rows.at(-1)[0],'reef');
 console.log(name, 'first title match', titles[0][0], 'expected',exact[0]?.[0]??'abstain');
}
const wrong=record('No action recorded','title', '/watch/ridge');
const retry=record(wrong,'thumb', '/watch/reef');
assert.equal(record(retry,'menu', '/menu/reef'),'First title /watch/ridge | Latest menu /menu/reef');
console.log('All six catalogs and wrong-first-click retention passed.');

// Exercise the real renderer and menu handler without a browser layout engine.
const main={
 children:[],
 set textContent(value){ this.children=[]; },
 append(child){ this.children.push(child); },
 querySelectorAll(){ return this.children.map(c=>c.menu).filter(m=>!m.hidden); }
};
const elements={main,output:{},'#layout':{value:'Grid'},'#scenario':{selectedIndex:0},'#reset':{}};
const document={
 querySelector:key=>elements[key],
 addEventListener(){},
 createElement(){
  const button={setAttribute(name,value){this[name]=value;}};
  const menu={hidden:true,parentElement:{querySelector:()=>button}};
  return {menu,button};
 }
};
const context={
 document,location:{pathname:'/'}, window:{scrollTo(){},addEventListener(){}},
 sessionStorage:{removeItem(){},setItem(key,value){this[key]=value;}}
};
vm.runInNewContext(js,context);
let count=0;
for(const [i,name] of names.entries()){
 elements['#scenario'].selectedIndex=i;
 elements['#scenario'].onchange();
 const rows=catalog(i);
 assert.equal(main.children.length,rows.length);
 assert.equal(elements.output.textContent,'No action recorded');
 for(const [index,card] of main.children.entries()){
  const [id,title,channel,views,age,duration]=rows[index];
  const path='/watch/'+id;
  const html=card.innerHTML;
  assert.deepEqual([...html.matchAll(/href="([^"]+)"/g)].map(m=>m[1]),[path,path]);
  for(const piece of [title,channel,views+' views',age+' ago',duration,'aria-label="More actions"','role="menuitem"']){
   assert.ok(html.includes(piece), name+' '+id+' '+piece);
  }
  card.querySelector=key=>key==='a'?{pathname:path}:card.menu;
  const click=isButton=>{
   const action={matches:sel=>isButton?sel==='button':sel==='a',closest:()=>card,
                 className:'title',pathname:path,setAttribute:card.button.setAttribute.bind(card.button)};
   main.onclick({target:{closest:()=>action}});
  };
  click(true);
  assert.equal(main.querySelectorAll().length,1);
  assert.equal(card.menu.hidden,false);
  assert.equal(card.button['aria-expanded'],'true');
  assert.ok(elements.output.textContent.endsWith('Latest menu /menu/'+id));
  click(false);
  assert.equal(card.menu.hidden,true);
  assert.equal(card.button['aria-expanded'],'false');
  assert.equal(context.sessionStorage['field-notes'],
   'First menu /menu/'+rows[0][0]+' | Latest title '+path);
  count++;
 }
}
console.log(count,'rendered cards and simulated menu/title sequences passed');
