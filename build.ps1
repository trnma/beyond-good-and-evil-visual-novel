# Builds dist\BeyondGoodAndEvil.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# Usage:  powershell -ExecutionPolicy Bypass -File build.ps1   [-Convert]   (-Convert regenerates data\bge_en.txt)
param([switch]$Convert)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Set-Location $root

if ($Convert -or -not (Test-Path "data\bge_en.txt")) {
    python -I tools\convert_bge.py source_text\pg4363.epub data\bge_en.txt
    if ($LASTEXITCODE -ne 0) { throw "conversion failed" }
}

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }

New-Item -ItemType Directory -Force dist | Out-Null
& $csc /nologo /target:winexe /optimize+ /platform:anycpu `
    /out:dist\BeyondGoodAndEvil.exe `
    /win32manifest:src\app.manifest `
    /resource:data\bge_en.txt,bge_en.txt `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    src\*.cs
if ($LASTEXITCODE -ne 0) { throw "build failed" }
Get-Item dist\BeyondGoodAndEvil.exe | Select-Object Name, Length, LastWriteTime
