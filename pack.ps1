# Writes Typonom-Setup.cmd: one double-clickable file that carries the readable source and installs Typonom on any Windows 10/11 PC.
$ErrorActionPreference = 'Stop'
$installer = @'
$ErrorActionPreference = 'Stop'
$me = $env:TYPONOM_SETUP; $dir = if ($env:TYPONOM_DIR) { $env:TYPONOM_DIR } else { "$env:LOCALAPPDATA\Programs\Typonom" }
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'Typonom.lnk'; $quiet = [bool]$env:TYPONOM_DIR
function Say($t, $c = 'Gray') { Write-Host "  $t" -ForegroundColor $c }
function Ask($t) { (Read-Host "  $t [Y/n]") -notmatch '^\s*n' }
$subl = "$env:APPDATA\Sublime Text\Packages", "$env:APPDATA\Sublime Text 3\Packages" | Where-Object { Test-Path $_ } | Select-Object -First 1
function Get-Claude { $env:Path += ";$env:USERPROFILE\.local\bin;$env:APPDATA\npm"; Get-Command claude -ErrorAction SilentlyContinue | Select-Object -First 1 }
Write-Host "`n  Typonom" -ForegroundColor Blue; Say "A desktop pet that eats your typos.`n"

Get-Process Typonom -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$dir\Typonom.exe" } | ForEach-Object { $_ | Stop-Process -Force; $_.WaitForExit(5000) | Out-Null }
if ($env:TYPONOM_ARG -eq '/uninstall') {
    if ((Test-Path "$dir\Typonom.exe") -and (Test-Path "$dir\src\Pets.cs")) { Remove-Item $dir -Recurse -Force }
    if (-not $quiet) {
        Remove-Item $link -ErrorAction SilentlyContinue
        if ($subl -and (Test-Path "$subl\Typonom\Typonom.py")) { Remove-Item "$subl\Typonom" -Recurse -Force }
        Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name Typonom -ErrorAction SilentlyContinue
    }
    Say 'Typonom is uninstalled. Your dictionary and settings are still in %APPDATA%\Typonom.' Green; exit 0
}

$new = -not (Test-Path "$dir\Typonom.exe")
Say 'Building Typonom on this PC...'
$parts = [regex]::Split([IO.File]::ReadAllText($me), '(?m)^#=[#]FILE (.+?)\r?\n')
for ($i = 1; $i -lt $parts.Count; $i += 2) {
    $f = Join-Path $dir $parts[$i].Trim(); New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null
    [IO.File]::WriteAllText($f, $parts[$i + 1], (New-Object Text.UTF8Encoding $true))
}
# With 'Stop', the first error line would end setup here, before the log is shown.
$ErrorActionPreference = 'Continue'
$log = & powershell -NoProfile -ExecutionPolicy Bypass -File "$dir\build.ps1" 2>&1 | ForEach-Object { "$_" } | Out-String
$ErrorActionPreference = 'Stop'
if ($LASTEXITCODE -ne 0) { Write-Host $log; throw 'The build failed. The messages above say why.' }
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($link); $s.TargetPath = "$dir\Typonom.exe"; $s.WorkingDirectory = $dir
if (-not $quiet) {
    $s.Save()
    # Typonom was called Blot at first: take over its settings and startup choice, then remove it.
    $run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; $old = "$env:LOCALAPPDATA\Programs\Blot"
    if ((Test-Path "$old\Blot.exe") -and (Test-Path "$old\src\Pets.cs")) {
        Get-Process Blot -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$old\Blot.exe" } | ForEach-Object { $_ | Stop-Process -Force; $_.WaitForExit(5000) | Out-Null }
        if ((Test-Path "$env:APPDATA\Blot\settings.json") -and -not (Test-Path "$env:APPDATA\Typonom\settings.json")) {
            New-Item -ItemType Directory -Force "$env:APPDATA\Typonom" | Out-Null; Copy-Item "$env:APPDATA\Blot\settings.json" "$env:APPDATA\Typonom"
        }
        # The Claude process Blot kept ready sits in that folder until it notices Blot has gone.
        for ($i = 0; $i -lt 20 -and (Test-Path "$env:APPDATA\Blot"); $i++) { Remove-Item "$env:APPDATA\Blot" -Recurse -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 300 }
        $new = [bool](Get-ItemProperty $run -ErrorAction SilentlyContinue).Blot      # started with Windows before, so it still does
        Remove-ItemProperty $run -Name Blot -ErrorAction SilentlyContinue
        Remove-Item (Join-Path (Split-Path $link) 'Blot.lnk') -ErrorAction SilentlyContinue; Remove-Item $old -Recurse -Force -ErrorAction SilentlyContinue
        Say 'Moved your settings over from Blot.'
    }
    # On for a new install only: an update keeps whatever was chosen in Typonom's menu.
    if ($new) { Set-ItemProperty $run -Name Typonom -Value "`"$dir\Typonom.exe`"" }
}
Say "Installed in $dir" Green
# Sublime Text hides its text from other apps, so it needs a small add-on. An update refreshes the one that is there.
if ($subl -and -not $quiet -and ((Test-Path "$subl\Typonom") -or (Ask 'Sublime Text is on this PC. Add Typonom to it too?'))) {
    New-Item -ItemType Directory -Force "$subl\Typonom" | Out-Null
    [IO.File]::WriteAllText("$subl\Typonom\Typonom.py", [IO.File]::ReadAllText("$dir\src\Typonom.py"))      # without the byte order mark
    Say 'Added to Sublime Text. It works there right away.' Green
}

if ($quiet) { Say "Claude found: $([bool](Get-Claude))"; exit 0 }
# Installing Claude Code and signing in happen in Anthropic's own installer and program, never through Typonom.
$todo = $false
if (-not (Get-Claude)) {
    $todo = $true; Say "One more step: Typonom needs Claude Code, which isn't on this PC yet." Yellow
    Say 'Install it from https://claude.com/claude-code, run "claude" in a terminal and sign in.' Yellow
    if (Ask 'Open that page now?') { Start-Process 'https://claude.com/claude-code' }
} else {
    $a = $null; try { $a = (& claude auth status --json 2>$null | Out-String) | ConvertFrom-Json } catch { }
    if (-not $a.loggedIn) { $todo = $true; Say 'One more step: run "claude" in a terminal and sign in with your Claude account.' Yellow }
}
if ($todo) { Say "Then open Typonom from the Start menu.`n" Green; Read-Host '  Press Enter to close' | Out-Null; exit 0 }
Start-Process "$dir\Typonom.exe"
Say "Typonom is on your desktop. Find it later in the Start menu.`n" Green; Start-Sleep 3; exit 0
'@
$head = @'
@echo off
rem Typonom setup. Double-click to install or update; run with /uninstall to remove.
rem Everything below the installer is Typonom's plain source code, compiled on your PC by the C# compiler that ships with Windows.
setlocal
set "TYPONOM_SETUP=%~f0"
set "TYPONOM_ARG=%~1"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$t=[IO.File]::ReadAllText($env:TYPONOM_SETUP); $a=$t.IndexOf('#=#'+'INSTALLER'); $b=$t.IndexOf('#=#'+'FILE '); & ([ScriptBlock]::Create($t.Substring($a,$b-$a)))"
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" if not defined TYPONOM_DIR pause
exit /b %RC%
'@
$out = "$head`n#=#INSTALLER`n$installer`n"
foreach ($f in @('build.ps1') + (Get-ChildItem "$PSScriptRoot\src" -File | Sort-Object Name | ForEach-Object { "src\$($_.Name)" })) {
    $out += "#=#FILE $f`n" + [IO.File]::ReadAllText("$PSScriptRoot\$f").TrimEnd() + "`n"
}
[IO.File]::WriteAllText("$PSScriptRoot\Typonom-Setup.cmd", ($out -replace "`r?`n", "`r`n"), (New-Object Text.UTF8Encoding $false))
"Wrote Typonom-Setup.cmd ({0:n0} KB)" -f ((Get-Item "$PSScriptRoot\Typonom-Setup.cmd").Length / 1KB)
