param([string]$Commit='')
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$head=(git rev-parse HEAD).Trim()
if($Commit -and $head -ne $Commit){throw 'HEAD does not match requested Commit.'}
if(git status --porcelain --untracked-files=normal){throw 'Working tree is not clean. Commit or stash source changes before publishing.'}
$remote=git remote get-url origin
if($remote -ne 'https://github.com/haruzitz/six-apples-launcher.git'){throw 'Unexpected origin remote'}
git pull --ff-only origin main
if($LASTEXITCODE){throw 'Cannot synchronize origin/main'}
$head=(git rev-parse HEAD).Trim()
$last=Get-Content update.json -Raw | ConvertFrom-Json
if($last.commit -eq $head){exit 0}
$v=[version]$last.version
$next="$($v.Major).$($v.Minor).$($v.Build+1)"
& ./release/package.ps1 -Version $next
& ./release/sign.ps1 -Version $next
git add -- SixApplesLauncherSetup.exe SHA256SUMS update.json icon.png
if($LASTEXITCODE){throw 'Staging failed'}
git commit -m "Six Apples Launcher v$next" -- SixApplesLauncherSetup.exe SHA256SUMS update.json icon.png
if($LASTEXITCODE){throw 'Release commit failed'}
git push origin main
if($LASTEXITCODE){throw 'Publication failed'}
