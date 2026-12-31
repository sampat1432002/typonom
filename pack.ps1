# Writes Blot-Setup.cmd: one double-clickable file that carries the readable source and installs Blot on any Windows 10/11 PC.
$ErrorActionPreference = 'Stop'
$installer = @'
$ErrorActionPreference = 'Stop'
$me = $env:BLOT_SETUP; $dir = if ($env:BLOT_DIR) { $env:BLOT_DIR } else { "$env:LOCALAPPDATA\Programs\Blot" }
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'Blot.lnk'; $quiet = [bool]$env:BLOT_DIR
function Say($t, $c = 'Gray') { Write-Host "  $t" -ForegroundColor $c }
function Ask($t) { (Read-Host "  $t [Y/n]") -notmatch '^\s*n' }
function Get-Claude { $env:Path += ";$env:USERPROFILE\.local\bin;$env:APPDATA\npm"; Get-Command claude -ErrorAction SilentlyContinue | Select-Object -First 1 }
Write-Host "`n  Blot" -ForegroundColor Blue; Say "A desktop pet that eats your typos.`n"

Get-Process Blot -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$dir\Blot.exe" } | ForEach-Object { $_ | Stop-Process -Force; $_.WaitForExit(5000) | Out-Null }
if ($env:BLOT_ARG -eq '/uninstall') {
    if ((Test-Path "$dir\Blot.exe") -and (Test-Path "$dir\src\Pets.cs")) { Remove-Item $dir -Recurse -Force }
    Remove-Item $link -ErrorAction SilentlyContinue
    Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name Blot -ErrorAction SilentlyContinue
    Say 'Blot is uninstalled. Your dictionary and settings are still in %APPDATA%\Blot.' Green; exit 0
}

$new = -not (Test-Path "$dir\Blot.exe")
Say 'Building Blot on this PC...'
$parts = [regex]::Split([IO.File]::ReadAllText($me), '(?m)^#=[#]FILE (.+?)\r?\n')
for ($i = 1; $i -lt $parts.Count; $i += 2) {
    $f = Join-Path $dir $parts[$i].Trim(); New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null
    [IO.File]::WriteAllText($f, $parts[$i + 1], (New-Object Text.UTF8Encoding $true))
}
$log = & powershell -NoProfile -ExecutionPolicy Bypass -File "$dir\build.ps1" 2>&1 | Out-String
if ($LASTEXITCODE -ne 0) { Write-Host $log; throw 'The build failed. The messages above say why.' }
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($link); $s.TargetPath = "$dir\Blot.exe"; $s.WorkingDirectory = $dir
if (-not $quiet) {
    $s.Save()
    # On for a new install only: an update keeps whatever was chosen in Blot's menu.
    if ($new) { Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name Blot -Value "`"$dir\Blot.exe`"" }
}
Say "Installed in $dir" Green

if ($quiet) { Say "Claude found: $([bool](Get-Claude))"; exit 0 }
if (-not (Get-Claude)) {
    Say "Blot talks to Claude through Claude Code, which isn't on this PC yet." Yellow
    if (Ask 'Install Claude Code from claude.ai now?') { & powershell -NoProfile -ExecutionPolicy Bypass -Command 'irm https://claude.ai/install.ps1 | iex' }
}
if (Get-Claude) {
    $a = $null; try { $a = (& claude auth status --json 2>$null | Out-String) | ConvertFrom-Json } catch { }
    if (-not $a.loggedIn) { Say 'Sign in with your Claude subscription in the browser window that opens.' Yellow; & claude auth login }
} else { Say 'Install Claude Code and sign in before you start Blot: https://claude.com/claude-code' Yellow }
Start-Process "$dir\Blot.exe"
Say "Blot is on your desktop. Find it later in the Start menu.`n" Green; Start-Sleep 3; exit 0
'@
$head = @'
@echo off
rem Blot setup. Double-click to install or update; run with /uninstall to remove.
rem Everything below the installer is Blot's plain source code, compiled on your PC by the C# compiler that ships with Windows.
setlocal
set "BLOT_SETUP=%~f0"
set "BLOT_ARG=%~1"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$t=[IO.File]::ReadAllText($env:BLOT_SETUP); $a=$t.IndexOf('#=#'+'INSTALLER'); $b=$t.IndexOf('#=#'+'FILE '); & ([ScriptBlock]::Create($t.Substring($a,$b-$a)))"
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" if not defined BLOT_DIR pause
exit /b %RC%
'@
$out = "$head`n#=#INSTALLER`n$installer`n"
foreach ($f in @('build.ps1') + (Get-ChildItem "$PSScriptRoot\src" -File | Sort-Object Name | ForEach-Object { "src\$($_.Name)" })) {
    $out += "#=#FILE $f`n" + [IO.File]::ReadAllText("$PSScriptRoot\$f").TrimEnd() + "`n"
}
[IO.File]::WriteAllText("$PSScriptRoot\Blot-Setup.cmd", ($out -replace "`r?`n", "`r`n"), (New-Object Text.UTF8Encoding $false))
"Wrote Blot-Setup.cmd ({0:n0} KB)" -f ((Get-Item "$PSScriptRoot\Blot-Setup.cmd").Length / 1KB)
