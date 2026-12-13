param([string]$OutputDir='dist')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
[void](New-Item -ItemType Directory -Force $OutputDir)
& "$fx\csc.exe" /nologo /platform:x64 /optimize /win32icon:ui\logo.ico /target:winexe /r:System.Web.Extensions.dll /r:System.Xaml.dll /r:System.IO.Compression.FileSystem.dll /r:System.IO.Compression.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:"$fx\WPF\WindowsBase.dll" /r:"$fx\WPF\PresentationFramework.dll" /r:"$fx\WPF\PresentationCore.dll" /resource:ui\Main.xaml,Main.xaml "/out:$OutputDir\AIRoute.exe" *.cs
if($LASTEXITCODE){throw 'Build failed'}
} finally {Pop-Location}
