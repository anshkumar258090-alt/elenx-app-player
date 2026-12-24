$ErrorActionPreference = 'Stop'
$elenxSrc = Split-Path -Parent $PSScriptRoot
$repoRoot = Split-Path -Parent $elenxSrc
$srcDir = Join-Path $elenxSrc 'online_installer_src'
$assetsDir = Join-Path $elenxSrc 'elenx_assets'
$outExe = 'c:\Users\MAXXXX\Downloads\Clone bluestck\Elenx_5.22.125.1001_P64_Online_Installer.exe'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sevenZr = 'C:\Program Files\BlueStacks_nxt\7zr.exe'
if (!(Test-Path $sevenZr)) {
    $sevenZr = Join-Path (Split-Path -Parent $repoRoot) 'staged_payload\ProgramFiles\7zr.exe'
}

if (!(Test-Path $csc)) { throw "Missing .NET 4.x csc.exe at $csc" }
if (!(Test-Path $sevenZr)) { throw "Missing 7zr.exe at $sevenZr" }

$argsList = @(
    '/nologo',
    '/codepage:65001',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    "/out:$outExe",
    "/win32icon:$(Join-Path $assetsDir 'ProductLogo.ico')",
    "/win32manifest:$(Join-Path $srcDir 'app.manifest')",
    "/resource:$(Join-Path $assetsDir 'ProductLogo.png'),ProductLogo.png",
    "/resource:$sevenZr,7zr.exe",
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Net.Http.dll',
    '/reference:System.Web.Extensions.dll',
    '/reference:System.Windows.Forms.dll',
    (Join-Path $srcDir 'Program.cs')
)

& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "csc.exe failed with exit code $LASTEXITCODE" }
Get-Item $outExe | Select-Object Name, Length, @{n='KB';e={[math]::Round($_.Length/1KB, 2)}}
