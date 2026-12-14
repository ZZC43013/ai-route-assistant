param([string]$Cache="$env:LOCALAPPDATA\AIRoute\v3",[string]$VcFile)
$ErrorActionPreference='Stop'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
$dst=Join-Path $PSScriptRoot 'offline'
New-Item -ItemType Directory -Force $dst | Out-Null
function Get-CheckedPackage($Name,$Url,$Hash){
 $source=Join-Path $Cache $Name
 $target=Join-Path $dst $Name
 if(Test-Path $target){$source=$target}
 if(!(Test-Path $source)){
  Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile "$target.part"
  $source="$target.part"
 }
 if((Get-FileHash $source -Algorithm SHA256).Hash -ne $Hash){throw "Check failed: $Name"}
 if($target -ne $source){Copy-Item -LiteralPath $source -Destination $target}
 if($source -eq "$target.part"){Remove-Item -LiteralPath $source}
}
Get-CheckedPackage 'ProxiFyre-v2.10.0-x64.zip' 'https://github.com/wiresock/proxifyre/releases/download/v2.10.0/ProxiFyre-v2.10.0-x64.zip' '52A1EA31F771CC8ACA89D736410B49024ADF97F4E82E22EE0096E8AF5E688944'
Get-CheckedPackage 'Windows.Packet.Filter.3.6.2.1.x64.msi' 'https://github.com/wiresock/ndisapi/releases/download/v3.6.2/Windows.Packet.Filter.3.6.2.1.x64.msi' '9C388C0B7F189F7FA98720BAE2CAECF7D64F30910838B80B438ECF8956B8502C'
$vc=Join-Path $dst 'VC_redist.x64.exe'
if(!$VcFile){$VcFile=$vc;if(!(Test-Path $vc)){Invoke-WebRequest -UseBasicParsing 'https://aka.ms/vc14/vc_redist.x64.exe' -OutFile $vc}}
$sig=Get-AuthenticodeSignature -LiteralPath $VcFile
if($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation,'){throw 'Microsoft signature verification failed'}
if($VcFile -ne $vc){Copy-Item -LiteralPath $VcFile -Destination $vc -Force}
Get-ChildItem -LiteralPath $dst -File | Get-FileHash | ForEach-Object {$_.Hash+'  '+(Split-Path $_.Path -Leaf)} | Set-Content "$PSScriptRoot\offline-hashes.txt" -Encoding Ascii
Write-Host 'Ready. Copy this whole folder to your offline PC. Install VC_redist.x64.exe if required. Do not redistribute the downloaded dependencies.'
