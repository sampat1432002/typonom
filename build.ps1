# Builds Typonom.exe with the C# compiler that ships inside Windows. Nothing to install.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$obj = Join-Path $root 'obj'
New-Item -ItemType Directory -Force $obj | Out-Null

# Turn Windows' own UI Automation type library into an interop assembly (embedded in the exe by /link).
$interop = Join-Path $obj 'Interop.UIA.dll'
if (-not (Test-Path $interop)) {
    Add-Type -TypeDefinition @'
using System; using System.Reflection; using System.Reflection.Emit; using System.Runtime.InteropServices; using System.Runtime.InteropServices.ComTypes;
public class TlbImp : ITypeLibImporterNotifySink {
    [DllImport("oleaut32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void LoadTypeLibEx(string file, int kind, out ITypeLib lib);
    public void ReportEvent(ImporterEventKind k, int code, string msg) { }
    public Assembly ResolveRef(object lib) { return null; }
    public static void Run(string outName) {
        ITypeLib lib; LoadTypeLibEx("UIAutomationCore.dll", 2, out lib);
        AssemblyBuilder ab = new TypeLibConverter().ConvertTypeLibToAssembly(lib, outName, 0, new TlbImp(), null, null, "UIA", null);
        ab.Save(outName);
    }
}
'@
    Push-Location $obj
    [Environment]::CurrentDirectory = $obj
    try { [TlbImp]::Run('Interop.UIA.dll') } finally { Pop-Location }
}

$refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Xaml.dll',
        'WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll' | ForEach-Object { "/r:$fw\$_" }
$out = Join-Path $root 'Typonom.exe'
$ico = Join-Path $obj 'typonom.ico'
$common = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/warn:3',"/link:$interop",
            "/win32manifest:$root\src\app.manifest","/out:$out") + $refs + (Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName)

function Invoke-Csc([string[]]$extra) {
    # Windows can hold on to a file that was just written or run, for a virus scan say. Wait for it, but not for errors in the code.
    for ($try = 1; $try -le 20; $try++) {
        $said = & "$fw\csc.exe" @common @extra
        if ($LASTEXITCODE -eq 0 -or -not ($said -match 'error (CS0016|CS1567):')) { break }
        Start-Sleep -Milliseconds 500
    }
    $said
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
}
# Typonom draws its own icon, so the first build renders it and the second embeds it.
if (-not (Test-Path $ico)) {
    Invoke-Csc @()
    Start-Process $out -ArgumentList '--icon', "`"$ico`"" -Wait
}
Invoke-Csc @("/win32icon:$ico")
$t = Start-Process $out -ArgumentList '--selftest', "`"$obj\selftest.txt`"" -Wait -PassThru
Get-Content "$obj\selftest.txt"
if ($t.ExitCode -ne 0) { throw 'Self-test failed.' }
"Built $out"
