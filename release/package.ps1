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


