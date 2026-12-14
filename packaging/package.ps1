param([string]$Iscc,[switch]$Personal,[string]$VcFile)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$version=([xml](Get-Content AIRoute.csproj -Raw)).Project.PropertyGroup.Version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid version'}
$base="AIRoute-$version-win-x64"
$out=Join-Path $pwd "artifacts\$version"
$stage=Join-Path $pwd ("dist\stage-"+[guid]::NewGuid())
New-Item -ItemType Directory -Force $stage,$out|Out-Null
if(!$Iscc){
 $nup=Join-Path $stage 'inno.nupkg'
 Invoke-WebRequest https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg -OutFile $nup
 if((Get-FileHash $nup).Hash -ne 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4'){throw 'Compiler checksum mismatch'}
 [IO.Compression.ZipFile]::ExtractToDirectory($nup,"$stage\inno")
 $Iscc="$stage\inno\tools\ISCC.exe"
}
$src=Join-Path $stage 'release'
& .\build.ps1 -OutputDir $src
& .\test.ps1 -Exe "$src\AIRoute.exe"
Copy-Item LICENSE,README.md,CHANGELOG.md -Destination $src
& $Iscc /Qp "/DBuildVersion=$version" "/DSourceRoot=$src" "/DOutputRoot=$out" packaging\AIRoute.iss
if($LASTEXITCODE){throw 'Installer build failed'}
Compress-Archive -Path "$src\*" -DestinationPath "$out\$base-Portable.zip" -Force
Copy-Item packaging\Prepare-Offline.ps1 $src
Compress-Archive -Path "$src\*" -DestinationPath "$out\$base-OfflineBuilder.zip" -Force
$files=@("$base-Portable.zip","$base-Setup.exe","$base-OfflineBuilder.zip")
$files | ForEach-Object { (Get-FileHash "$out\$_").Hash.ToLower()+"  $_" } | Set-Content "$out\SHA256SUMS.txt" -Encoding ascii
if($Personal){
 $personalDir=Join-Path $pwd "dist\private-$version"
 New-Item -ItemType Directory -Force $personalDir|Out-Null
 & "$src\Prepare-Offline.ps1" -VcFile $VcFile
 Compress-Archive -Path "$src\*" -DestinationPath "$personalDir\$base-OfflineFull.zip" -Force
 (Get-FileHash "$personalDir\$base-OfflineFull.zip").Hash | Set-Content "$personalDir\SHA256.txt" -Encoding ascii
}
Write-Output "Output: $out"

