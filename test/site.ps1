# Checks excluding sites in every installed browser, side by side, with throwaway profiles. Nothing appears on screen.
# Its files go to the temp folder: Firefox cannot open a profile with a very long path.
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $root = Split-Path $PSScriptRoot; $obj = "$env:TEMP\typonom-site"; $port = 8765
Remove-Item $obj -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory -Force $obj | Out-Null
$refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll' | ForEach-Object { "/r:$fw\$_" }
& "$fw\csc.exe" /nologo /platform:x64 /target:exe /codepage:65001 /main:SiteTest "/link:$root\obj\Interop.UIA.dll" "/out:$obj\SiteTest.exe" $refs (Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName) "$PSScriptRoot\Site.cs"
if ($LASTEXITCODE) { exit 1 }
Set-Content "$obj\inner.html" '<!doctype html><title>inner</title><div contenteditable aria-label="inner box">inner text</div>'
$srv = Start-Process python -ArgumentList '-I', '-m', 'http.server', $port, '--bind', '127.0.0.1', '--directory', "`"$obj`"" -WindowStyle Hidden -PassThru
for ($i = 0; $i -lt 50; $i++) { try { (New-Object Net.Sockets.TcpClient "127.0.0.1", $port).Close(); break } catch { Start-Sleep -Milliseconds 100 } }      # a browser that comes too early shows an error page
$runs = @()
try {
  foreach ($b in @(@('msedge', "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"), @('chrome', "$env:ProgramFiles\Google\Chrome\Application\chrome.exe"), @('firefox', "$env:ProgramFiles\Mozilla Firefox\firefox.exe"))) {
    $n = $b[0]; if (-not (Test-Path $b[1])) { "== ${n}: not installed"; continue }
    Set-Content "$obj\$n.html" "<!doctype html><title>TYPONOM-SITE-$n</title><textarea aria-label=`"outer box`">hello</textarea><iframe src=`"http://127.0.0.1:$port/inner.html`"></iframe><iframe srcdoc=`"<div contenteditable aria-label='srcdoc box'>x</div>`"></iframe>"
    $prof = "$obj\profile-$n"; New-Item -ItemType Directory -Force $prof | Out-Null; $url = "http://localhost:$port/$n.html"
    if ($n -eq 'firefox') { Set-Content "$prof\user.js" 'user_pref("browser.aboutwelcome.enabled",false);user_pref("browser.shell.checkDefaultBrowser",false);user_pref("datareporting.policy.dataSubmissionEnabled",false);user_pref("termsofuse.bypassNotification",true);user_pref("browser.startup.homepage_override.mstone","ignore");'; $a = "-no-remote -profile \`"$prof\`" -url $url" }
    else { $a = "--user-data-dir=\`"$prof\`" --no-first-run --no-default-browser-check --force-renderer-accessibility --disable-backgrounding-occluded-windows --disable-features=CalculateNativeWinOcclusion $url" }
    $p = Start-Process "$obj\SiteTest.exe" -ArgumentList "$n `"$($b[1])`" `"$a`" `"$obj`"" -RedirectStandardOutput "$obj\$n.txt" -WindowStyle Hidden -PassThru; [void]$p.Handle      # the handle keeps its exit code
    $runs += @{ name = $n; prof = $prof; p = $p }
  }
  $bad = 0
  foreach ($r in $runs) { if (-not $r.p.WaitForExit(60000)) { $r.p.Kill(); 'FAIL  took too long'; $bad++ } else { $bad += $r.p.ExitCode }; "== $($r.name)"; Get-Content "$obj\$($r.name).txt" }
} finally {
  Stop-Process -Id $srv.Id -Force; $all = Get-CimInstance Win32_Process
  foreach ($r in $runs) {
    $mine = @($all | Where-Object { $_.CommandLine -like "*$($r.prof)*" -and $_.Name -eq "$($r.name).exe" } | ForEach-Object ProcessId)
    $all | Where-Object { $mine -contains $_.ProcessId -or ($_.Name -eq "$($r.name).exe" -and $mine -contains $_.ParentProcessId) } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
  }
}
exit $bad
