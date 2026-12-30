# A made-up web page that only this computer can open.
$l=[Net.HttpListener]::new();$l.Prefixes.Add('http://127.0.0.1:8123/');$l.Start()
$filler=1..60|ForEach-Object{"<p>Kitchen tip $_ : keep sugar dry.</p>"}
$menus=@'
<title>Menus</title><style>.m{position:absolute;background:#fff;border:1px solid #888;padding:4px;z-index:9}.m[hidden]{display:none}.m>*{display:block;padding:4px 14px}.s{position:relative}.s>.m{display:none;left:95%;top:0}.s:hover>.m,.s:focus-within>.m{display:block}</style><h1>Holiday plans</h1><div id=bar></div><ul id=l></ul><div id=c role=img aria-label=Canvas tabindex=0 style="width:260px;height:90px;background:#9cf">Canvas</div><p><a href="/recipes-page">Recipe list</a></p><label>Color <select id=k onchange="did('color '+this.value)"><option>red<option>green<option>blue</select></label><div><div id=a style="cursor:pointer;display:inline-block" onclick="t(am)">Account</div><div id=am class=m hidden><div onclick="did('settings')">Settings</div><div onclick="did('dark')">Dark mode</div></div></div><div id=cm class=m role=menu hidden><div role=menuitem tabindex=-1 onclick="did('duplicate')">Duplicate</div><div role=menuitem tabindex=-1 onclick="did('front')">Bring to front</div></div><script>
function shut(){document.querySelectorAll('.m').forEach(m=>{m.hidden=true});document.querySelectorAll('[aria-expanded]').forEach(b=>b.setAttribute('aria-expanded','false'))}
function did(x){document.title='did '+x;shut()}
function t(m,b){let h=m.hidden;shut();m.hidden=!h;document.querySelectorAll('.s>.m').forEach(x=>x.hidden=false);if(b)b.setAttribute('aria-expanded',String(h))}
let i=(n,x)=>`<div role=menuitem tabindex=-1 onclick="did('${x}')">${n}</div>`,sub=(n,b)=>`<div class=s role=menuitem aria-haspopup=menu tabindex=-1>${n}<div class=m role=menu>${b}</div></div>`;
let menu=(n,b,l)=>`<span style="position:relative"><button aria-haspopup=menu aria-expanded=false ${l?`aria-label="${l}"`:''} onclick="t(this.nextElementSibling,this)">${n}</button><span class=m role=menu hidden>${b}</span></span> `;
bar.innerHTML=menu('File',i('New','new')+sub('Export',i('PDF','export pdf')+i('PNG','export png')))+menu('Sort',i('Name','sort name')+i('Date','sort date')+i('Size','sort size'));
l.innerHTML=[['Beach trip','beach'],['City walk','city'],['Mountain hike','mountain']].map(([n,k])=>`<li>${n} `+menu('⋯',i('Rename','rename '+k)+sub('Share',i('Copy link','copylink '+k)+i('Email it','email '+k)),'More options')+'</li>').join('');
c.oncontextmenu=e=>{e.preventDefault();shut();cm.style.left=e.pageX+'px';cm.style.top=e.pageY+'px';cm.hidden=false};
addEventListener('mousedown',e=>{if(!e.target.closest('.m')&&!e.target.closest('button')&&e.target!=a)shut()});addEventListener('blur',shut);addEventListener('keydown',e=>{if(e.key=='Escape')shut()});
</script>
'@
while($true){
  $c=$l.GetContext();$pan=$c.Request.Url.AbsolutePath -like '/pancakes*'
  $t=if($c.Request.Url.AbsolutePath -like '/menus*'){$menus}elseif($pan){'<title>Pancakes for four</title><h1>Pancakes for four</h1><p>Flour, milk, eggs.</p><a href="/">Home</a>'}else{
    '<title>Kitchen notes</title><h1>Kitchen notes</h1><nav><a href="/pancakes">Pancakes</a> <a href="/soup">Soup</a></nav><label>Name <input id=n></label> <label><input type=checkbox> Newsletter</label> <button>Show more</button>'+($filler -join '')}
  $b=[Text.Encoding]::UTF8.GetBytes("<!doctype html><meta charset=utf-8><html lang=en>$t");$c.Response.ContentType='text/html; charset=utf-8'
  try{$c.Response.OutputStream.Write($b,0,$b.Length);$c.Response.Close()}catch{}
}
