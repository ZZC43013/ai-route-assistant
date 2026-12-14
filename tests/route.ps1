$ErrorActionPreference='Stop'
if(Get-Process ProxiFyre -ErrorAction SilentlyContinue){throw 'An engine is already running'}
if((Get-Service ndisrd).Status -ne 'Running'){throw 'Driver not running'}
$work=Join-Path $env:TEMP ('AIRoute-flow-'+[guid]::NewGuid())
New-Item -ItemType Directory $work | Out-Null
dotnet publish "$PSScriptRoot/RouteCheck.csproj" -c Release --no-self-contained -o $work
if($LASTEXITCODE){throw 'publish failed'}
Push-Location $work
try {
 Copy-Item RouteCheck.exe selected.exe
 Copy-Item RouteCheck.exe control.exe
 $p=Start-Process .\RouteCheck.exe -WindowStyle Hidden -WorkingDirectory $work -PassThru -Wait
 Get-Content result.txt
 if($p.ExitCode){throw "Check $work"}
}finally{Pop-Location}
