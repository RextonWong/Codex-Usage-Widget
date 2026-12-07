param([switch]$AutoStart)
$ErrorActionPreference = 'Stop'
$destination = Join-Path $env:LOCALAPPDATA 'CodexUsageWidget'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'CodexUsageWidget.exe') -Destination $destination -Force
$exe = Join-Path $destination 'CodexUsageWidget.exe'
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'Codex Usage.lnk'))
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $destination
$shortcut.Description = 'Codex remaining usage and recent prompt tokens'
$shortcut.Save()
if ($AutoStart) {
    New-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'CodexUsageWidget' -Value ('"' + $exe + '"') -PropertyType String -Force | Out-Null
}
Start-Process -FilePath $exe -WindowStyle Hidden
