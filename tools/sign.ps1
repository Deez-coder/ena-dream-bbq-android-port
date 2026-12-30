# Signs a cleaned APK with the port's own key: keys\bbq-port.keystore, its password in keys\password.txt. Makes both the first time (random password), as in the owner's other ports.
# KEEP THE keys FOLDER and a copy of it elsewhere: without it no later version installs over this one. Never share it, never put it into an archive or repository.
# Usage: powershell -ExecutionPolicy Bypass -File tools\sign.ps1 <release, e.g. 1.0.0-beta-1-build-1>
param([Parameter(Mandatory)][string]$Release)
$jdk = 'C:\Program Files\Unity\Hub\Editor\2021.3.45f2\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin'
$tools = (Get-ChildItem "$env:USERPROFILE\Tools\android-sdk\build-tools" -Directory | Sort-Object Name | Select-Object -Last 1).FullName
$keys = Join-Path (Split-Path $PSScriptRoot) 'keys'; $key = "$keys\bbq-port.keystore"; $pass = "$keys\password.txt"
if ((Test-Path $key) -ne (Test-Path $pass)) { Write-Host "Key and password don't belong together in $keys, nothing changed"; exit 1 }
if (-not (Test-Path $key)) {
    if (Get-ChildItem "$env:USERPROFILE\re\ena\releases\*\share\*.apk" -ErrorAction SilentlyContinue) { Write-Host 'A signed release exists but its key is gone: bring the keys folder back.'; exit 1 }
    New-Item -ItemType Directory -Force $keys | Out-Null; $b = New-Object byte[] 24; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    [IO.File]::WriteAllText($pass, ([Convert]::ToBase64String($b) -replace '[+/=]', 'x'))
    & "$jdk\keytool.exe" -genkeypair -keystore $key -storetype PKCS12 -storepass:file $pass -alias bbq-port -keyalg RSA -keysize 4096 -validity 18000 -dname 'CN=BBQ Port'
    if ($LASTEXITCODE -or -not (Test-Path $key)) { Remove-Item $pass; Write-Host 'No key was made.'; exit 1 }
    Write-Host "New key: $key"
}
$dir = "$env:USERPROFILE\re\ena\releases\$Release"; $in = "$dir\unsigned.apk"; $share = "$dir\share"; $out = "$share\bbq-port-$Release.apk"; $aligned = "$dir\aligned.apk"
if (-not (Test-Path $in)) { Write-Host "Not there: $in"; exit 1 }
New-Item -ItemType Directory -Force $share | Out-Null
& "$tools\zipalign.exe" -f -P 16 4 $in $aligned; if ($LASTEXITCODE) { exit 1 }
& "$jdk\java.exe" -jar "$tools\lib\apksigner.jar" sign --ks $key --ks-key-alias bbq-port --ks-pass "file:$pass" --out $out $aligned; $bad = $LASTEXITCODE; Remove-Item $aligned
if ($bad) { Write-Host 'Not signed.'; exit 1 }
Remove-Item "$out.idsig" -ErrorAction SilentlyContinue
& "$jdk\java.exe" -jar "$tools\lib\apksigner.jar" verify --print-certs $out | Select-String 'DN|certificate SHA-256'; if ($LASTEXITCODE) { exit 1 }
[IO.File]::WriteAllText("$share\sha256.txt", "$((Get-FileHash $out -Algorithm SHA256).Hash.ToLower())  $(Split-Path $out -Leaf)`n")
Write-Host "Done: $out"
