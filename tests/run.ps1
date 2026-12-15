$ErrorActionPreference = "Stop"
if (Get-Process -Name 'vodka*','larp*' -ErrorAction SilentlyContinue) { throw "Close the game first" }
$root = Split-Path $PSScriptRoot
$work = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("Haru test " + [Guid]::NewGuid().ToString("N")))
$work = $work.FullName
$exe = Join-Path $work "Haru Launcher.exe"
Copy-Item -LiteralPath (Join-Path $root "Haru Launcher.exe") -Destination $exe
New-Item -ItemType Directory -Force (Join-Path $work "saves\presets"),(Join-Path $work "cache") | Out-Null
Copy-Item -LiteralPath (Join-Path $root "saves\presets\prologo.zip") -Destination (Join-Path $work "saves\presets\prologo.zip")
Copy-Item -LiteralPath (Join-Path $root "saves\presets\prologo-reforma-casa.zip") -Destination (Join-Path $work "saves\presets\prologo-reforma-casa.zip")
foreach ($zip in 'truekeys-0.4.4-windows.zip','GTA-VI-Controller-Icons-v0.8.11-Windows-x64.zip','NativeSettings-vise-v0.2.1.zip','NativeSettings-scripthookvi-v0.2.1.zip','gta6-discord-rpc-windows-x64.zip','VISE-Runner-Bundle-0.5.2-windows-x64.zip','ViceCrash-v1.2.0-win64.zip','ViceMon-v1.2.0-win64.zip') {
  $srcZip = Join-Path $root ("cache\" + $zip)
  if (Test-Path -LiteralPath $srcZip) { Copy-Item -LiteralPath $srcZip -Destination (Join-Path $work ("cache\" + $zip)) -Force }
}
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$work\ProfileTests.exe" "/r:$exe" "/r:System.IO.Compression.FileSystem.dll" "$PSScriptRoot\ProfileTests.cs"
if ($LASTEXITCODE) { throw "Smoke build failed" }
if (Get-Process -Name 'vodka*','larp*' -ErrorAction SilentlyContinue) { throw "Close the game first" }
& "$work\ProfileTests.exe"
if ($LASTEXITCODE) { throw "Smoke failed ($work)" }
