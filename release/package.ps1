param([Parameter(Mandatory=$true)][version]$Version)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
if ($Version.Build -lt 0) {throw "Expected major.minor.patch"}
$stage=Join-Path $PWD '.pack/payload'
if(Test-Path $stage){Move-Item -LiteralPath $stage -Destination (Join-Path $PWD (".pack/previous-"+[guid]::NewGuid().ToString("N")))}
New-Item -ItemType Directory -Force "$stage/web/assets",distribution | Out-Null
if(!(Test-Path .pack/obfuscar/tools/Obfuscar.Console.exe)){
 Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/obfuscar/2.2.38/obfuscar.2.2.38.nupkg' -OutFile .pack/obfuscar.zip
 if((Get-FileHash .pack/obfuscar.zip).Hash -ne 'B4C90A7CBA01D2B86B85B2F3B285B63E09731B3030F7E9FE7CFC6297F9B720FA'){throw "Unexpected Obfuscar package"}
 Expand-Archive .pack/obfuscar.zip .pack/obfuscar
}
if(!(Test-Path .pack/node_modules/terser/bin/terser)){
 Copy-Item release/package*.json .pack/
 npm.cmd ci --prefix .pack --ignore-scripts --no-fund --no-audit
 if($LASTEXITCODE){throw "Terser unavailable"}
}
& .\build.ps1
& .\.pack\obfuscar\tools\Obfuscar.Console.exe -s release/obfuscar.xml
if($LASTEXITCODE){throw 'Obfuscation failed'}
Copy-Item '.pack/obfuscated/Haru Launcher.exe',Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.WinForms.dll,WebView2Loader.dll,release/WebView2-LICENSE.txt,release/WebView2-NOTICE.txt $stage
Copy-Item web/index.html,web/style.css "$stage/web"
Copy-Item web/assets/apple-*.mp3,web/assets/haru-apple.png,web/assets/photo-*.jpg,web/assets/bite-*.png,web/assets/six-apples.png,web/assets/vice.png,web/assets/intro.mp4 "$stage/web/assets"
if(Test-Path web/assets/fonts){Copy-Item web/assets/fonts "$stage/web/assets/fonts" -Recurse}
if(Test-Path saves/presets){New-Item -ItemType Directory -Force "$stage/saves" | Out-Null; Copy-Item saves/presets "$stage/saves/presets" -Recurse}
New-Item -ItemType Directory -Force cache,"$stage/cache" | Out-Null
$baselineAssets = @(
  @{ Name='truekeys-0.4.1-windows.zip'; Url='https://github.com/FiveNine/truekeys/releases/download/v0.4.1/truekeys-0.4.1-windows.zip'; Hash='35CD3A0456836B48788AD5BF694110161495C8B5A0F8CA1799CE5328D5F4CFDD' },
  @{ Name='GTA-VI-Controller-Icons-v0.8.11-Windows-x64.zip'; Url='https://github.com/thyaguster/gta-vi-controller-icons-mod/releases/download/v0.8.11/GTA-VI-Controller-Icons-v0.8.11-Windows-x64.zip'; Hash='1940C962394049ECB85EE4CD7A93441E8BB074BD4A9D94F40CF64127F6FD2598' },
  @{ Name='NativeSettings-vise-v0.2.1.zip'; Url='https://git.gtahub.st/rdtg/native-settings/releases/download/release3/NativeSettings-vise-v0.2.1.zip'; Hash='A6630A414CAC2F0E3DC10C835FBEC04F441FB6A98F66C35F52A81AEE5C788952' },
  @{ Name='NativeSettings-scripthookvi-v0.2.1.zip'; Url='https://git.gtahub.st/rdtg/native-settings/releases/download/release3/NativeSettings-scripthookvi-v0.2.1.zip'; Hash='AB5B996A1862FAB4D19498D18BFB8ECAC3A1DF312639488FC6C46150717353E1' },
  @{ Name='gta6-discord-rpc-windows-x64.zip'; Url='https://github.com/michaelpopi1/GTA-VI-Rich-Presence/releases/download/v1.0.3/gta6-discord-rpc-windows-x64.zip'; Hash='424FAE862FD7728A711862CBC1F115865AECCDED70ADE9C4EEDAB1DBDD9872A1' },
  @{ Name='VISE-Runner-Bundle-0.5.2-windows-x64.zip'; Url='https://github.com/letilav0/VISE/releases/download/v0.5.2/VISE-Runner-Bundle-0.5.2-windows-x64.zip'; Hash='715C8F97E31BFD4DB2AE50A44C9996AB4CDF128B8E2601503694243EA89FEF4E' },
  @{ Name='ViceCrash-v1.2.0-win64.zip'; Url='https://github.com/PEVsufferer/ViceCrash/releases/download/v1.2.0/ViceCrash-v1.2.0-win64.zip'; Hash='65CDF5E0C396DB177FBA241D058F922E73400C643BB80134884D17F1C7243826' },
  @{ Name='open-all-interiors-v1.zip'; Url='https://github.com/AvixWinner/open-all-interiors/releases/download/v1/open-all-interiors-v1.zip'; Hash='BF6F4EBE4F73BD7A102A0AD9119F931E6EEA29174AEE8E2A65A65690A1293F0E' },
  @{ Name='ViceMon-v1.2.0-win64.zip'; Url='https://github.com/PEVsufferer/ViceMon/releases/download/v1.2.0/ViceMon-v1.2.0-win64.zip'; Hash='FD612BE2DADC7F7FBE5216814D8E3E6FF9CB19A935BEF525A4D8B87A4CDFC055' }
)
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
foreach ($a in $baselineAssets) {
  $cacheFile = Join-Path 'cache' $a.Name
  if (!(Test-Path -LiteralPath $cacheFile) -or (Get-FileHash -LiteralPath $cacheFile -Algorithm SHA256).Hash -ne $a.Hash) {
    Invoke-WebRequest -Uri $a.Url -OutFile $cacheFile -UseBasicParsing
    if ((Get-FileHash -LiteralPath $cacheFile -Algorithm SHA256).Hash -ne $a.Hash) { throw "Unexpected baseline asset SHA-256: $($a.Name)" }
  }
  Copy-Item -LiteralPath $cacheFile -Destination "$stage/cache/$($a.Name)" -Force
}
foreach($file in 'app.js','language.js','appearance.js','keys.js','essentials.js','setup.js','start.js','ports.js','pt.js'){
 node .pack/node_modules/terser/bin/terser "web/$file" -c -m -o "$stage/web/$file"
 if($LASTEXITCODE){throw "Minification failed: $file"}
 node --check "$stage/web/$file"
 if($LASTEXITCODE){throw "JS syntax: $file"}
}
$Version.ToString() | Set-Content "$stage/haru.version" -Encoding ascii
"[Build]`nVersion=$Version" | Set-Content .pack/version.ini -Encoding ascii
& "$HOME\AppData\Local\Programs\Inno Setup 6\ISCC.exe" /Qp release/Haru.iss
if($LASTEXITCODE){throw 'Installer failed'}
Get-FileHash distribution/HaruLauncherSetup.exe


