$ErrorActionPreference = 'Stop'
$framework = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /out:"$PSScriptRoot\CodexUsageWidget.exe" /reference:"$wpf\PresentationFramework.dll" /reference:"$wpf\PresentationCore.dll" /reference:"$wpf\WindowsBase.dll" /reference:"$framework\System.Xaml.dll" /reference:"$framework\System.Web.Extensions.dll" "$PSScriptRoot\Widget.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
