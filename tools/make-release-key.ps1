# Makes the key that signs Hydralum's public releases. Run it once, ever: phones only accept updates signed with the
# same key. The key and its password stay on this computer, outside the repo.
param([string]$Folder = (Join-Path $HOME '.android'), [securestring]$Password)

$ErrorActionPreference = 'Stop'
$key = Join-Path $Folder 'hydralum-release.jks'
$settings = Join-Path $Folder 'hydralum-release.properties'
if ((Test-Path $key) -or (Test-Path $settings)) { Write-Host "There already is a key in $Folder. Keep using that one."; exit 1 }

$keytool = 'keytool'
if ($env:JAVA_HOME -and (Test-Path (Join-Path $env:JAVA_HOME 'bin\keytool.exe'))) { $keytool = Join-Path $env:JAVA_HOME 'bin\keytool.exe' }

function ConvertTo-PlainText([securestring]$Secret) { (New-Object System.Net.NetworkCredential('', $Secret)).Password }

if ($Password) { $plain = ConvertTo-PlainText $Password }
else {
    while ($true) {
        $plain = ConvertTo-PlainText (Read-Host 'Pick a password for the key (letters and numbers, at least 8)' -AsSecureString)
        if ($plain -notmatch '^[A-Za-z0-9]{8,}$') { Write-Host 'Only letters and numbers, at least 8 of them.'; continue }
        if ((ConvertTo-PlainText (Read-Host 'Type it again' -AsSecureString)) -ceq $plain) { break }
        Write-Host "Those weren't the same."
    }
}
if ($plain -notmatch '^[A-Za-z0-9]{8,}$') { Write-Host 'Only letters and numbers, at least 8 of them.'; exit 1 }

New-Item -ItemType Directory -Force $Folder | Out-Null
$env:HYDRALUM_KEY_PASSWORD = $plain      # not on the command line, where other programs could read it
try {
    & $keytool -genkeypair -keystore $key -storetype PKCS12 -alias hydralum -keyalg RSA -keysize 4096 -validity 18250 -dname 'CN=Hydralum' -storepass:env HYDRALUM_KEY_PASSWORD
    if ($LASTEXITCODE -ne 0) { Write-Host 'The key could not be made.'; exit 1 }
} finally { $env:HYDRALUM_KEY_PASSWORD = $null }
[IO.File]::WriteAllText($settings, "file=$($key.Replace('\', '/'))`nalias=hydralum`npassword=$plain`n")

Write-Host ''
Write-Host 'Done. Copy both of these somewhere safe, like a USB stick, and never share them:'
Write-Host "  $key"
Write-Host "  $settings"
