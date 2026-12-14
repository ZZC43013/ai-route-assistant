param([switch]$LaunchApp)
$ErrorActionPreference='Stop'
$version=([xml](Get-Content "$PSScriptRoot\..\AIRoute.csproj" -Raw)).Project.PropertyGroup.Version
$zip=(Resolve-Path "$PSScriptRoot\..\artifacts\$version\AIRoute-$version-win-x64-Portable.zip").Path
$work=Join-Path $env:TEMP ("AI Route update "+[guid]::NewGuid())
dotnet publish "$PSScriptRoot\UpdateCheck.csproj" -c Release -o $work
if($LASTEXITCODE){throw 'Test harness build failed'}
$exe=Join-Path $work 'AIRoute.exe'
function Invoke-UpdateTest([string]$Arguments){
 $process=Start-Process -FilePath $exe -ArgumentList $Arguments -WorkingDirectory $work -WindowStyle Hidden -PassThru
 if(!$process.WaitForExit(45000) -or $process.ExitCode){
  if(Test-Path "$work\error.txt"){Get-Content "$work\error.txt"}
  throw "Test failed in $work"
 }
}
Write-Output $work
Invoke-UpdateTest ('feed "'+$zip+'" '+$version)
Write-Output "PASS release parsing, downgrade prevention, tamper rejection, extraction"
$before=(Get-FileHash $exe).Hash
Invoke-UpdateTest 'fail'
for($i=0;$i -lt 160 -and !(Test-Path "$work\rollback.ok");$i++){Start-Sleep -Milliseconds 500}
if(!(Test-Path "$work\rollback.ok") -or (Get-FileHash $exe).Hash -ne $before){throw 'Rollback failed'}
Write-Output "PASS failed child rolled back, original hash and resume flag preserved"
if($LaunchApp){
 for($i=0;$i -lt 20 -and (Get-Process AIRoute -ErrorAction SilentlyContinue);$i++){Start-Sleep -Milliseconds 200}
 if(Get-Process AIRoute -ErrorAction SilentlyContinue){throw 'Real app already running'}
 Invoke-UpdateTest 'success'
 $stage=Get-Content "$work\stage.txt"
 try{
  for($i=0;$i -lt 150 -and (Test-Path $stage);$i++){Start-Sleep -Milliseconds 500}
  if((Test-Path $stage) -or !(Get-Process AIRoute -ErrorAction SilentlyContinue|Where-Object Path -eq $exe) -or (Get-FileHash $exe).Hash -ne (Get-FileHash "$work\candidate.exe").Hash){throw 'New version failed to confirm'}
  Write-Output "PASS real application confirmed new version"
 }finally{
  Get-Process AIRoute -ErrorAction SilentlyContinue|Where-Object Path -eq $exe|Stop-Process
 }
}
