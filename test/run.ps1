# Live checks in real apps, one after another (they need the keyboard focus, so they can't overlap).
# Each waits for five quiet seconds first. Typonom is locked to the test windows for the whole run.
# It opens windows and types by itself for about two minutes: tell whoever is at the PC first.
param([string[]]$Kinds = @('edit','rich','wpf','password','web','webrich','notepad'))
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $root = Split-Path $PSScriptRoot; $obj = "$root\obj"; $exe = "$obj\TyponomLive.exe"
& "$fw\csc.exe" /nologo /platform:x64 /target:winexe "/out:$exe" "/lib:$fw\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:WindowsFormsIntegration.dll /r:UIAutomationClient.dll /r:UIAutomationTypes.dll "/r:$fw\System.Xaml.dll" "/r:$fw\System.Web.Extensions.dll" "$PSScriptRoot\Live.cs"
if ($LASTEXITCODE) { exit 1 }
$one = 'I has went to the store yesterday and buyed some apples. Their realy good, becuase the farmer grow them hisself.'
$two = $one + '\n\nThis paragraph is fine.\nWe was happy about teh weather, and it were sunny all day.'
$env:TYPONOM_ONLY = 'TYPONOM-LIVE'       # part of every test window's title
for ($i = 0; (Get-Process LogonUI -ErrorAction SilentlyContinue) -and $i -lt 5400; $i++) { Start-Sleep 2 }      # typing can't be simulated on a locked PC
$run = "$obj\run"; New-Item -ItemType Directory -Force $run | Out-Null; Copy-Item "$root\Typonom.exe" "$run\Typonom.exe"      # its own copy, so the build isn't locked
$app = Start-Process "$run\Typonom.exe" -PassThru; Start-Sleep 6
try {
  foreach ($k in $Kinds) {
    Remove-Item "$obj\$k.txt","$obj\$k-*.png" -ErrorAction SilentlyContinue
    $text = if ($k -eq 'password') { 'my secret pasword is hunter two' } elseif ($k -eq 'edit') { $one } else { $two }
    $want = if ($k -eq 'password') { $text } elseif ($k -eq 'edit') { 'really good, because the farmer' } else { 'happy about the weather' }
    foreach ($try in 1..4) {
      Start-Process $exe -ArgumentList $k,"`"$obj\$k`"","`"$text`"","`"$want`"" -Wait
      if (-not ((Get-Content "$obj\$k.txt" -First 1) -like 'SKIPPED: *front*')) { break }     # someone clicked elsewhere: wait for the next pause
    }
    "== " + ((Get-Content "$obj\$k.txt") -join "`n")
  }
  $app.Refresh(); "Typonom: {0:n1}s CPU over {1:n0}s, {2:n0} MB" -f $app.CPU, ((Get-Date) - $app.StartTime).TotalSeconds, ($app.WorkingSet64 / 1MB)
} finally { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
