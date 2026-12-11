param([Parameter(Mandatory=$true)][string]$Commit)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
if((git rev-parse HEAD) -ne $Commit -or (git status --porcelain --untracked-files=normal)){throw 'Push main from a clean checkout of the commit to publish.'}
if(!(Test-Path distribution/.git)){throw 'Clone the public distribution repository into distribution first.'}
$remote=git -C distribution remote get-url origin
if($remote -ne 'https://github.com/haruzitz/haru-launcher.git'){throw 'Unexpected distribution remote'}
git -C distribution pull --ff-only origin main
if($LASTEXITCODE){throw 'Cannot synchronize the public channel'}
$last=Get-Content distribution/update.json -Raw | ConvertFrom-Json
if($last.commit -eq $Commit){exit 0}
$v=[version]$last.version
$next="$($v.Major).$($v.Minor).$($v.Build+1)"
& ./release/package.ps1 -Version $next
& ./release/sign.ps1 -Version $next
git -C distribution add -- README.md RELEASE.md icon.png welcome.png SHA256SUMS HaruLauncherSetup.exe update.json .github/workflows/windows.yml
if($LASTEXITCODE){throw 'Staging failed'}
git -C distribution commit -m "Haru Launcher v$next" -- README.md RELEASE.md icon.png welcome.png SHA256SUMS HaruLauncherSetup.exe update.json .github/workflows/windows.yml
if($LASTEXITCODE){throw 'Release commit failed'}
git -C distribution push origin main
if($LASTEXITCODE){throw 'Publication failed'}
