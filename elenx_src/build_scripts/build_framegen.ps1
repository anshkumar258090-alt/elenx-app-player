$ErrorActionPreference = 'Stop'
$elenxSrc = Split-Path -Parent $PSScriptRoot
$repoRoot = Split-Path -Parent $elenxSrc
$buildRoot = Split-Path -Parent $repoRoot
$fgDir = Join-Path $elenxSrc 'framegen_src'
$assetsDir = Join-Path $elenxSrc 'elenx_assets'
$outExe = Join-Path $fgDir 'ElenxFrameGen.exe'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (!(Test-Path $csc)) { throw "Missing .NET 4.x csc.exe at $csc" }

$argsList = @(
    '/nologo',
    '/codepage:65001',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    "/out:$outExe",
    "/win32icon:$(Join-Path $assetsDir 'ProductLogo.ico')",
    "/win32manifest:$(Join-Path $fgDir 'app.manifest')",
    "/resource:$(Join-Path $assetsDir 'ProductLogo.png'),ProductLogo.png",
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Web.Extensions.dll',
    '/reference:System.Windows.Forms.dll',
    (Join-Path $fgDir 'NativeMethods.cs'),
    (Join-Path $fgDir 'BoostEngine.cs'),
    (Join-Path $fgDir 'Program.cs')
)

& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "csc.exe failed with exit code $LASTEXITCODE" }

# Sync compiled ElenxFrameGen.exe into staged_bins & staged_payload\ProgramFiles if present
$stagedBins = Join-Path $buildRoot 'staged_bins'
$stagedPf = Join-Path $buildRoot 'staged_payload\ProgramFiles'
if (Test-Path $stagedBins) { Copy-Item $outExe (Join-Path $stagedBins 'ElenxFrameGen.exe') -Force }
if (Test-Path $stagedPf)   { Copy-Item $outExe (Join-Path $stagedPf   'ElenxFrameGen.exe') -Force }

Get-Item $outExe | Select-Object Name, Length, @{n='KB';e={[math]::Round($_.Length/1KB, 2)}}
