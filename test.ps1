param([string]$Exe="$PSScriptRoot\dist\AIRoute.exe")
$ErrorActionPreference='Stop'
$dir=Join-Path ([IO.Path]::GetTempPath()) ("AIRoute-"+[guid]::NewGuid())
New-Item -ItemType Directory $dir | Out-Null
Copy-Item -LiteralPath $Exe -Destination $dir
Push-Location $dir
try {
  $link=(New-Object -ComObject WScript.Shell).CreateShortcut("$dir\shortcut-test.lnk")
  $link.TargetPath="$env:windir\System32\notepad.exe"
  $link.Save()
  foreach($arg in '--test','--smoke'){
    $proc=Start-Process -FilePath "$dir\AIRoute.exe" -ArgumentList $arg -WorkingDirectory $dir -PassThru -WindowStyle Hidden
    if(!$proc.WaitForExit(30000)){throw "Timeout $arg"}
    if($proc.ExitCode -ne 0){throw (Get-Content test-error.txt -Raw)}
    Write-Output "$arg OK"
  }
  Write-Output "Local diagnostics: $dir"
} finally {Pop-Location}
