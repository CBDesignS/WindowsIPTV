$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$title = 'Windows IPTV'
$answer = [Windows.Forms.MessageBox]::Show('Uninstall Windows IPTV?', $title, 'YesNo', 'Question')
if ($answer -ne 'Yes') { exit }
$removeSettings = [Windows.Forms.MessageBox]::Show(
    'Also remove saved IPTV services and the theme preference?', $title, 'YesNo', 'Question') -eq 'Yes'

try {
    $app = Join-Path $PSScriptRoot 'WindowsIPTV.exe'
    if (Test-Path -LiteralPath $app) { Remove-Item -LiteralPath $app -ErrorAction Stop }
    $shell = New-Object -ComObject WScript.Shell
    foreach ($folder in 'Programs', 'DesktopDirectory') {
        $shortcut = Join-Path ([Environment]::GetFolderPath($folder)) 'Windows IPTV.lnk'
        if ((Test-Path -LiteralPath $shortcut) -and $shell.CreateShortcut($shortcut).TargetPath -eq $app) {
            Remove-Item -LiteralPath $shortcut
        }
    }
    if ($removeSettings) {
        $settings = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'WindowsIPTV'
        foreach ($name in 'login.dat', 'theme.txt') {
            $file = Join-Path $settings $name
            if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
        }
    }
    $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\WindowsIPTV'
    if (Test-Path -LiteralPath $key) { Remove-Item -LiteralPath $key }
    Remove-Item -LiteralPath $PSCommandPath
    if (-not (Get-ChildItem -LiteralPath $PSScriptRoot -Force | Select-Object -First 1)) {
        Remove-Item -LiteralPath $PSScriptRoot
    }
    [void][Windows.Forms.MessageBox]::Show('Windows IPTV was uninstalled.', $title)
} catch {
    [void][Windows.Forms.MessageBox]::Show(
        "Uninstall could not finish. Close Windows IPTV and try again.`r`n`r`n$($_.Exception.Message)",
        $title, 'OK', 'Error')
    exit 1
}
