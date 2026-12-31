# A made-up window with buttons that count their clicks. "go" in the command file puts them back, "move" moves them 200 pixels.
param($Folder)
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$f=[Windows.Forms.Form]@{Text='Lake shop';StartPosition='Manual';Location='60,330';Size='900,330'};$n=0;$all=@()
foreach($t in 'Forecast','Send','Delete all','Buy now'){
  $b=[Windows.Forms.Button]@{Text=$t;Left=30;Top=20+60*$n;Width=140;Height=40};$n++;$f.Controls.Add($b);$all+=$b
  $b.Add_Click({param($s,$e) Add-Content "$Folder/clicks.txt" "$($s.Text) at $($s.Left)"})
}
$timer=[Windows.Forms.Timer]@{Interval=15}
$timer.Add_Tick({if(Test-Path "$Folder/do.txt"){try{$c=[IO.File]::ReadAllText("$Folder/do.txt");[IO.File]::Delete("$Folder/do.txt")}catch{return}
  foreach($b in $all){$b.Left=if($c -eq 'move'){230}else{30}};$f.Refresh();Set-Content "$Folder/done.txt" $c}})
$timer.Start();[Windows.Forms.Application]::Run($f)
