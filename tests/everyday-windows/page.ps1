# A made-up web page that only this computer can open.
$l=[Net.HttpListener]::new();$l.Prefixes.Add('http://127.0.0.1:8765/');$l.Start()
$filler=1..60|ForEach-Object{"<p>Kitchen tip $_ : keep sugar dry.</p>"}
while($true){
  $c=$l.GetContext();$pan=$c.Request.Url.AbsolutePath -like '/pancakes*'
  $t=if($pan){'<title>Pancakes for four</title><h1>Pancakes for four</h1><p>Flour, milk, eggs.</p><a href="/">Home</a>'}else{
    '<title>'+$(if($c.Request.Url.AbsolutePath -like '/music*'){'Quiet music'}else{'Kitchen notes'})+'</title><h1>Kitchen notes</h1><nav><a href="/pancakes">Pancakes</a> <a href="/soup">Soup</a></nav><label>Name <input id=n></label> <label><input type=checkbox> Newsletter</label> <button>Show more</button>'+($filler -join '')}
  $b=[Text.Encoding]::UTF8.GetBytes("<!doctype html><meta charset=utf-8><html lang=en>$t");$c.Response.ContentType='text/html; charset=utf-8'
  try{$c.Response.OutputStream.Write($b,0,$b.Length);$c.Response.Close()}catch{}
}
