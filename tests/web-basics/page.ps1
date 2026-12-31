# Made-up web pages that only this computer can open: a shop with a video that plays, news that change and a search box.
param([string]$Video)
$l=[Net.HttpListener]::new();$l.Prefixes.Add('http://127.0.0.1:8124/');$l.Start()
$film=[IO.File]::ReadAllBytes($Video)
$shop=@'
<title>Trail shop</title><style>body{font:16px sans-serif;margin:0}header{display:flex;gap:16px;padding:12px;background:#eee;align-items:center}#sug{position:absolute;background:#fff;border:1px solid #888;z-index:5}#sug div{padding:6px 20px}video{width:420px}.card{display:inline-block;width:200px;border:1px solid #ccc;margin:8px;padding:8px}#state{position:fixed;right:8px;bottom:8px;background:#ffc;padding:6px}</style>
<header><a href="/shop" aria-label="Trail shop home">Trail shop</a><nav><a href="/page/pricing">Pricing</a> <a href="/page/about">About us</a></nav>
<form id=f role=search action="/results" autocomplete=off style="position:relative"><input id=q name=q type=text placeholder="Search products" aria-label="Search products"><button type=button id=clr aria-label="Clear search" hidden>×</button><button aria-label="Search">🔍</button><div id=sug role=listbox hidden></div></form><button id=more onclick="say('details shown')">See details</button></header>
<p id=news>News</p>
<div id=player><video id=v src="/film.mp4" autoplay loop></video><div><button id=pp aria-label="Pause">⏸</button> <button id=big onclick="player.requestFullscreen()">Full screen</button></div></div>
<div class=card><a href="/page/boots"><h3>Red mountain boots</h3><span>From 80 euro, new this week</span></a></div><div class=card><a href="/page/tent"><h3>Small tent</h3><span>Two people</span></a></div>
<div id=state role=status>player loading</div><p style="margin-top:1600px">END</p><script>
const pp=document.getElementById('pp');// In full screen Windows sees only what is inside the player, so the state goes along.
let extra='';function show(){(document.fullscreenElement||document.body).append(state);state.textContent='player is '+(v.paused?'paused':'playing')+(document.fullscreenElement?' full':'')+' '+extra+' speed '+v.playbackRate+' volume '+Math.round(v.volume*100)+(v.muted?' muted':'')+(document.pictureInPictureElement?' small window':'')+([...v.textTracks].some(t=>t.mode=='showing')?' captions on':' captions off')}
if(location.search.includes('cc')){for(const [l,n] of [['en','English'],['de','Deutsch']]){const t=document.createElement('track');t.kind='subtitles';t.label=n;t.srclang=l;t.src=URL.createObjectURL(new Blob(['WEBVTT\n\n00:00.000 --> 09:00.000\nwords on the picture'],{type:'text/vtt'}));v.append(t)}}
for(const e of ['ratechange','volumechange','enterpictureinpicture','leavepictureinpicture'])v.addEventListener(e,show);v.textTracks.addEventListener('change',show)
function say(x){extra=x;show()}
v.onplay=v.onpause=()=>{pp.setAttribute('aria-label',v.paused?'Play':'Pause');pp.textContent=v.paused?'▶':'⏸';show()};document.onfullscreenchange=show;
pp.onclick=()=>v.paused?v.play():v.pause();
let n=0;setInterval(()=>{news.textContent='News '+(++n)+' · '+'x'.repeat(n%30);if(location.search.includes('title'))document.title='Trail shop ('+n+')'},300);
q.oninput=()=>{clr.hidden=!q.value;sug.hidden=!q.value;sug.innerHTML=[' for men',' for women',' sale'].map(x=>'<div role=option>'+q.value+x+'</div>').join('')};
clr.onclick=()=>{q.value='';q.oninput()};
if(location.search.includes('native')){v.controls=true;pp.remove();big.remove()}
if(location.search.includes('stop'))v.autoplay=false,v.pause(),v.removeAttribute('autoplay'),v.onpause();
if(location.search.includes('app'))f.onsubmit=e=>{e.preventDefault();document.title='Results for '+q.value;say('results for '+q.value);sug.hidden=true};
if(location.search.includes('bare'))[...f.querySelectorAll('button')].forEach(b=>b.remove());show()</script>
'@
while($true){
  $c=$l.GetContext();$path=$c.Request.Url.AbsolutePath
  try{
    if($path -eq '/film.mp4'){
      $from=0;$to=$film.Length-1
      if($c.Request.Headers['Range'] -match 'bytes=(\d+)-(\d*)'){$from=[int]$Matches[1];if($Matches[2]){$to=[Math]::Min($to,[int]$Matches[2])};$c.Response.StatusCode=206;$c.Response.Headers['Content-Range']="bytes $from-$to/$($film.Length)"}
      $c.Response.ContentType='video/mp4';$c.Response.Headers['Accept-Ranges']='bytes';$c.Response.ContentLength64=$to-$from+1;$c.Response.OutputStream.Write($film,$from,$to-$from+1);$c.Response.Close();continue
    }
    $t=if($path -eq '/shop'){$shop}elseif($path -eq '/results'){$q=[Net.WebUtility]::HtmlEncode($c.Request.QueryString['q']);"<title>Results for $q</title><h1>Results for $q</h1><a href=/shop>Back to the shop</a>"}
      else{$n=[Net.WebUtility]::HtmlEncode($path.Split('/')[-1]);"<title>Page $n</title><h1>Page $n</h1><a href=/shop>Back to the shop</a>"}
    $b=[Text.Encoding]::UTF8.GetBytes("<!doctype html><html lang=en><meta charset=utf-8>$t");$c.Response.ContentType='text/html; charset=utf-8';$c.Response.OutputStream.Write($b,0,$b.Length);$c.Response.Close()
  }catch{}
}
