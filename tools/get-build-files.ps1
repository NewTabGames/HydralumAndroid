# Downloads what a build needs that isn't in this repo: FusionCore's runtime, and the game libraries made from the
# AmongUs.GameLibs.Android package. Everything already in place is kept; -Force replaces it.
param([switch]$Force)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'      # the progress bar makes Windows PowerShell's downloads crawl
$FusionCore = 'bf4c69d9d4724e4eff058664a5be0a1d9cfd4e61'     # the commit App/ is based on
$GameLibs = '2026.9.29'                                      # the newest Android package
$Unity = '2022.3.62f3'                                       # the game's Unity version

$repo = Split-Path $PSScriptRoot -Parent
$main = Join-Path $repo 'App\fusionApp\src\main'
$others = Join-Path $repo 'Others'
$temp = Join-Path ([IO.Path]::GetTempPath()) ('hydralum-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force $temp | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-Web([string]$Url, [string]$To) {
    New-Item -ItemType Directory -Force (Split-Path $To -Parent) | Out-Null
    for ($try = 1; ; $try++) {
        try { Invoke-WebRequest $Url -OutFile $To -UseBasicParsing; return }
        catch { if ($try -ge 4) { throw "Could not download ${Url}: $_" }; Start-Sleep -Seconds (5 * $try) }
    }
}
function Test-Needed([string]$Path) { $Force -or -not (Test-Path $Path) }

try {
    $raw = "https://raw.githubusercontent.com/All-Of-Us-Mods/FusionCore/$FusionCore/fusionApp/src/main"
    foreach ($name in 'BepInEx-arm64.zip', 'dotnet-arm64.zip', 'il2cpp2mono-arm64.zip') {
        $to = Join-Path $main "assets\$name"
        if (-not (Test-Needed $to)) { continue }
        Write-Host "FusionCore: $name"
        $part = Join-Path $temp $name
        Get-Web "$raw/assets/$name" $part
        if ($name -eq 'BepInEx-arm64.zip') {
            # Dumping the game's assemblies on the phone only costs time and space
            $zip = [IO.Compression.ZipFile]::Open($part, 'Update')
            try {
                $entry = $zip.GetEntry('config/BepInEx.cfg')
                $reader = New-Object IO.StreamReader($entry.Open()); $text = $reader.ReadToEnd(); $reader.Dispose()
                if ($text -notmatch 'DumpDummyAssemblies = true') { throw 'BepInEx.cfg has changed, check DumpDummyAssemblies' }
                $entry.Delete()
                $writer = New-Object IO.StreamWriter($zip.CreateEntry('config/BepInEx.cfg').Open())
                $writer.Write($text.Replace('DumpDummyAssemblies = true', 'DumpDummyAssemblies = false')); $writer.Dispose()
            } finally { $zip.Dispose() }
        }
        New-Item -ItemType Directory -Force (Split-Path $to -Parent) | Out-Null
        Move-Item -Force $part $to
    }
    foreach ($name in 'libSystem.Globalization.Native', 'libSystem.IO.Compression.Native', 'libSystem.Native',
        'libSystem.Security.Cryptography.Native.OpenSsl', 'libclrjit', 'libcoreclr', 'libcrypto', 'libdobby',
        'libmscordaccore', 'libmscordbi', 'libssl') {
        $to = Join-Path $main "jniLibs\arm64-v8a\$name.so"
        if (Test-Needed $to) { Write-Host "FusionCore: $name.so"; Get-Web "$raw/jniLibs/arm64-v8a/$name.so" $to }
    }

    # BepInEx's own DLLs, out of FusionCore's zip
    $core = Join-Path $others 'fusion-core'
    if (Test-Needed (Join-Path $core 'BepInEx.Core.dll')) {
        $out = Join-Path $temp 'bepinex'
        [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $main 'assets\BepInEx-arm64.zip'), $out)
        New-Item -ItemType Directory -Force $core | Out-Null
        Copy-Item -Force (Join-Path $out 'core\*.dll') $core
    }
    $refs = Join-Path $others 'refs\bepinex'
    if (Test-Needed (Join-Path $refs 'BepInEx.Core.dll')) {
        New-Item -ItemType Directory -Force $refs | Out-Null
        foreach ($mask in '0Harmony.dll', 'BepInEx.*.dll', 'Il2CppInterop.Common.dll', 'Il2CppInterop.HarmonySupport.dll', 'Il2CppInterop.Runtime.dll', 'MonoMod.*.dll') {
            Copy-Item -Force (Join-Path $core $mask) $refs
        }
    }

    # The game libraries the menus compile against
    $interop = Join-Path $others 'refs\interop'
    if (Test-Needed (Join-Path $interop 'Assembly-CSharp.dll')) {
        Write-Host "Game libraries: AmongUs.GameLibs.Android $GameLibs"
        $package = Join-Path $temp 'gamelibs.zip'; $managed = Join-Path $temp 'managed.zip'
        Get-Web "https://nuget.bepinex.dev/v3/package/amongus.gamelibs.android/$GameLibs/amongus.gamelibs.android.$GameLibs.nupkg" $package
        Get-Web "https://github.com/All-Of-Us-Mods/FusionCore.UnityDependencies/releases/download/$Unity/Managed.zip" $managed
        [IO.Compression.ZipFile]::ExtractToDirectory($package, (Join-Path $temp 'gamelibs'))
        [IO.Compression.ZipFile]::ExtractToDirectory($managed, (Join-Path $temp 'managed'))
        $made = Join-Path $temp 'interop'
        & dotnet run -c Release --project (Join-Path $PSScriptRoot 'InteropGen') -- --gamelibs (Join-Path $temp 'gamelibs\build') (Join-Path $temp 'managed') $made
        if ($LASTEXITCODE -ne 0) { throw 'The game libraries could not be made.' }
        New-Item -ItemType Directory -Force $interop | Out-Null
        Copy-Item -Force (Join-Path $made '*.dll') $interop
    }
    Write-Host 'Everything a build needs is in place.'
} finally { Remove-Item -Recurse -Force $temp }
