param([Parameter(Mandatory=$true)][version]$Version)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$stage='.pack/payload'
if((Get-Content "$stage/haru.version" -Raw).Trim() -ne $Version.ToString()){throw 'Staging version mismatch'}
$c=[System.Security.Cryptography.CspParameters]::new(24)
$c.KeyContainerName='HaruLauncher-Updates-v1'
$c.Flags=[Security.Cryptography.CspProviderFlags]::UseExistingKey
$rsa=[System.Security.Cryptography.RSACryptoServiceProvider]::new($c)
if($rsa.ToXmlString($false) -ne (Get-Content release/public.xml -Raw).Trim()){throw 'Wrong local signing key'}
$hash=(Get-FileHash SixApplesLauncherSetup.exe -Algorithm SHA256).Hash
$bytes=[Text.Encoding]::UTF8.GetBytes("HaruLauncher|$Version|$hash")
$sig=[Convert]::ToBase64String($rsa.SignData($bytes,[Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256')))
$rsa.Dispose()
$utf8=New-Object Text.UTF8Encoding($false)
$manifest=@{commit=(git rev-parse HEAD);version=$Version.ToString();sha256=$hash;signature=$sig}|ConvertTo-Json -Compress
[IO.File]::WriteAllText((Join-Path $PWD 'update.json'),$manifest,$utf8)
"$($hash.ToLowerInvariant())  SixApplesLauncherSetup.exe" | Set-Content SHA256SUMS -Encoding ascii
Copy-Item web/assets/haru-apple.png icon.png -Force
