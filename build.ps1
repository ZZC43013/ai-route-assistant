param([string]$OutputDir='dist\publish')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 dotnet publish .\AIRoute.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o $OutputDir
 if($LASTEXITCODE){throw 'Publish failed'}
}finally{Pop-Location}
