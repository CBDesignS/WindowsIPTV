$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1')
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output = Join-Path $PSScriptRoot 'dist'
$source = Join-Path $PSScriptRoot 'installer'
& $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$output\WindowsIPTV-Setup.exe" `
    "/win32icon:$PSScriptRoot\WindowsIPTV.ico" "/resource:$output\WindowsIPTV.exe,WindowsIPTV.exe" `
    "/resource:$source\Uninstall.ps1,Uninstall.ps1" /reference:Microsoft.CSharp.dll "$source\Setup.cs"
if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed ($LASTEXITCODE)." }
