# Makes Others/ready-made/ready-made.zip: the files BepInEx makes on its first start, so phones with little memory don't
# have to. Run it again for every new Among Us version. It needs two files out of the game's APK:
#   lib/arm64-v8a/libil2cpp.so  and  assets/bin/Data/Managed/Metadata/global-metadata.dat
param([Parameter(Mandatory)][string]$GameCode, [Parameter(Mandatory)][string]$Metadata, [string]$Unity = '2022.3.62f3')

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$out = Join-Path (Split-Path $PSScriptRoot -Parent) 'Others\ready-made'
$temp = Join-Path ([IO.Path]::GetTempPath()) ('hydralum-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force $temp, $out | Out-Null
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
try {
    # The same Unity libraries BepInEx downloads on the phone
    $libs = Join-Path $temp 'unity.zip'
    Invoke-WebRequest "https://unity.bepinex.dev/libraries/$($Unity -replace 'f\d+$', '').zip" -OutFile $libs -UseBasicParsing
    [IO.Compression.ZipFile]::ExtractToDirectory($libs, (Join-Path $temp 'unity'))
    $made = Join-Path $temp 'interop'
    & dotnet run -c Release --project (Join-Path $PSScriptRoot 'InteropGen') -- $GameCode $Metadata $Unity (Join-Path $temp 'unity') $made
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path (Join-Path $made 'Assembly-CSharp.dll'))) { throw 'The files could not be made.' }

    $file = Join-Path $out 'ready-made.zip'
    if (Test-Path $file) { Remove-Item $file }
    $zip = [IO.Compression.ZipFile]::Open($file, 'Create')
    try {
        # Which game they're for has to be the first entry
        $writer = New-Object IO.StreamWriter($zip.CreateEntry('made-for.txt').Open())
        $writer.Write((Get-FileHash $GameCode -Algorithm MD5).Hash.ToLower()); $writer.Dispose()
        foreach ($one in Get-ChildItem $made -File | Sort-Object Name) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $one.FullName, $one.Name, 'Optimal') | Out-Null
        }
    } finally { $zip.Dispose() }
    Write-Host "Done: $file ($([math]::Round((Get-Item $file).Length / 1MB, 1)) MB)"
} finally { Remove-Item -Recurse -Force $temp }
