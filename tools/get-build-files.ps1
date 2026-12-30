# Downloads what a build needs that isn't in this repo: FusionCore's runtime, and the game libraries made from the
# AmongUs.GameLibs.Android package. Everything already in place is kept; -Force replaces it.
param([switch]$Force)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'      # the progress bar makes Windows PowerShell's downloads crawl
$FusionCore = 'bf4c69d9d4724e4eff058664a5be0a1d9cfd4e61'     # the commit App/ is based on
$GameLibs = '2026.9.29'                                      # the newest Android package
$Unity = '2022.3.62f3'                                       # the game's Unity version
$Compiler = '10.0.5'                                         # crossgen2, the same version as FusionCore's .NET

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

    # Dobby's DobbyCodePatch also takes the write access from the next page of memory when a hook ends right at the end of one,
    # whoever that page belongs to. The game then crashes at some random later moment. Here it stops at the hook's last byte.
    $dobby = Join-Path $main 'jniLibs\arm64-v8a\libdobby.so'; $at = 0x16e0c
    $wrong = '1503138bb702088a077000943f0317ebe1000054e00313aae10316aae20318aabd6f0094f70319aa'
    $right = '1503138bb70600d1f702088a067000943f0317ebc1000054e00313aae10316aae20318aabc6f0094'
    $bytes = [IO.File]::ReadAllBytes($dobby); $there = -join ($bytes[$at..($at + $wrong.Length / 2 - 1)] | ForEach-Object { $_.ToString('x2') })
    if ($there -eq $wrong) {
        Write-Host 'FusionCore: fixing libdobby.so'
        for ($i = 0; $i -lt $right.Length; $i += 2) { $bytes[$at + $i / 2] = [Convert]::ToByte($right.Substring($i, 2), 16) }
        [IO.File]::WriteAllBytes($dobby, $bytes)
    } elseif ($there -ne $right) { throw 'libdobby.so has changed, check DobbyCodePatch' }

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

    # What tools/precompile.ps1 needs: the compiler, and .NET itself
    $crossgen = Join-Path $others 'crossgen2'
    if (Test-Needed (Join-Path $crossgen 'tools\crossgen2.exe')) {
        Write-Host "crossgen2 $Compiler"
        $package = Join-Path $temp 'crossgen2.zip'; $id = 'microsoft.netcore.app.crossgen2.win-x64'
        Get-Web "https://api.nuget.org/v3-flatcontainer/$id/$Compiler/$id.$Compiler.nupkg" $package
        if (Test-Path $crossgen) { Remove-Item -Recurse -Force $crossgen }
        [IO.Compression.ZipFile]::ExtractToDirectory($package, $crossgen)
        $signed = Get-AuthenticodeSignature (Join-Path $crossgen 'tools\crossgen2.exe')
        if ($signed.Status -ne 'Valid' -or $signed.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') { Remove-Item -Recurse -Force $crossgen; throw 'crossgen2 is not signed by Microsoft' }
    }
    $net = Join-Path $others 'refs\dotnet'
    if (Test-Needed (Join-Path $net 'System.Private.CoreLib.dll')) {
        $out = Join-Path $temp 'dotnet'
        [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $main 'assets\dotnet-arm64.zip'), $out)
        New-Item -ItemType Directory -Force $net | Out-Null
        Get-ChildItem $out -Recurse -Filter *.dll | Copy-Item -Force -Destination $net
    }

    # BepInEx's DLLs go into the app compiled ahead; Others/fusion-core keeps the plain ones
    $bepInEx = Join-Path $main 'assets\BepInEx-arm64.zip'
    $zip = [IO.Compression.ZipFile]::OpenRead($bepInEx)
    try { $plain = $zip.GetEntry('core/0Harmony.dll').Length -eq (Get-Item (Join-Path $core '0Harmony.dll')).Length } finally { $zip.Dispose() }
    if ($plain) {
        Write-Host 'FusionCore: compiling BepInEx ahead'
        $ready = Join-Path $temp 'ready'; $part = Join-Path $temp 'BepInEx-ready.zip'
        & (Join-Path $PSScriptRoot 'precompile.ps1') -Files (Get-ChildItem $core -Filter *.dll).FullName -To $ready
        # A new zip: one that .NET changed in place can't be read from start to end anymore, which is how the app reads it
        $old = [IO.Compression.ZipFile]::OpenRead($bepInEx); $new = [IO.Compression.ZipFile]::Open($part, 'Create')
        try {
            foreach ($entry in $old.Entries) {
                $to = $new.CreateEntry($entry.FullName)
                if ($entry.FullName.EndsWith('/')) { continue }
                $file = Join-Path $ready $entry.Name
                $in = if ($entry.FullName -eq "core/$($entry.Name)" -and (Test-Path $file)) { [IO.File]::OpenRead($file) } else { $entry.Open() }
                $out = $to.Open(); $in.CopyTo($out); $out.Dispose(); $in.Dispose()
            }
        } finally { $new.Dispose(); $old.Dispose() }
        Move-Item -Force $part $bepInEx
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
