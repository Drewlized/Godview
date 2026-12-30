#Requires -Version 7
# Two tests that sometimes fail on a slow computer, four times each.
$bad = 0
foreach ($i in 1..4) { foreach ($t in 'Obstruction', 'TakeoverTrial') {
  $o = @(pwsh -NoProfile -File "tests/$t.ps1" 2>&1); $c = $LASTEXITCODE; if ($c) { $bad++ }
  "@A $t $i exit $c"
  $o | Where-Object { "$_" -cmatch '^FAIL' } | Select-Object -First 4 | ForEach-Object { "@F $("$_".Substring(0, [Math]::Min(300, "$_".Length)))" }
} }
exit [int]($bad -gt 0)
