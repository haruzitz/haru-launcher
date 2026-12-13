$ErrorActionPreference = "Stop"
if (Get-Process -Name 'vodka*','larp*' -ErrorAction SilentlyContinue) { throw "Close the game first" }
$root = Split-Path $PSScriptRoot
$work = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("Haru test " + [Guid]::NewGuid().ToString("N")))
$work = $work.FullName
$exe = Join-Path $work "Haru Launcher.exe"
Copy-Item -LiteralPath (Join-Path $root "Haru Launcher.exe") -Destination $exe
New-Item -ItemType Directory -Force (Join-Path $work "saves\presets") | Out-Null
Copy-Item -LiteralPath (Join-Path $root "saves\presets\prologo.zip") -Destination (Join-Path $work "saves\presets\prologo.zip")
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$work\ProfileTests.exe" "/r:$exe" "/r:System.IO.Compression.FileSystem.dll" "$PSScriptRoot\ProfileTests.cs"
if ($LASTEXITCODE) { throw "Smoke build failed" }
if (Get-Process -Name 'vodka*','larp*' -ErrorAction SilentlyContinue) { throw "Close the game first" }
& "$work\ProfileTests.exe"
if ($LASTEXITCODE) { throw "Smoke failed ($work)" }
