param([string]$Exe="$PSScriptRoot\..\dist\stable\AIRoute.exe")
$ErrorActionPreference='Stop'
if(Get-Process ProxiFyre -ErrorAction SilentlyContinue){throw 'An engine is already running'}
if((Get-Service ndisrd).Status -ne 'Running'){throw 'Driver not running'}
$work=Join-Path $env:TEMP ('AIRoute-flow-'+[guid]::NewGuid())
New-Item -ItemType Directory $work | Out-Null
Copy-Item $Exe $work
Push-Location $work
try {
 & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /nologo /out:RouteCheck.exe "$PSScriptRoot\RouteCheck.cs"
 if($LASTEXITCODE){throw 'Build failed'}
 Copy-Item RouteCheck.exe selected.exe
 Copy-Item RouteCheck.exe control.exe
 $p=Start-Process .\RouteCheck.exe -WindowStyle Hidden -WorkingDirectory $work -PassThru -Wait
 Get-Content result.txt
 if($p.ExitCode){throw "Check $work"}
}finally{Pop-Location}
