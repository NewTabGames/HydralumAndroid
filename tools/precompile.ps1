# Compiles .NET files ahead for the phone (ReadyToRun), so it doesn't have to at every start. The normal code stays inside,
# and .NET uses that wherever the ready part doesn't fit. Every file goes on its own, so each one can still be replaced alone.
param([Parameter(Mandatory)][string[]]$Files, [Parameter(Mandatory)][string]$To, [string[]]$With = @())

$ErrorActionPreference = 'Stop'
$others = Join-Path (Split-Path $PSScriptRoot -Parent) 'Others'
$compiler = Join-Path $others 'crossgen2\tools\crossgen2.exe'
if (-not (Test-Path $compiler)) { throw 'Run tools/get-build-files.ps1 first: crossgen2 is missing.' }
if ($Files.Count -eq 1) { $Files = $Files[0] -split ';' }
$refs = @((Join-Path $others 'refs\dotnet'), (Join-Path $others 'fusion-core')) + $With
New-Item -ItemType Directory -Force $To | Out-Null

$waiting = [Collections.Generic.Queue[string]]::new([string[]]$Files); $running = @()
while ($waiting.Count -or $running.Count) {
    while ($waiting.Count -and $running.Count -lt [Math]::Max(2, [Environment]::ProcessorCount / 2)) {
        $file = $waiting.Dequeue(); $out = Join-Path $To (Split-Path $file -Leaf)
        if (Test-Path $out) { Remove-Item $out }
        # JitNoInline: a small method that was built into its callers couldn't be patched anymore. Busy code is compiled again
        # in the game, and that does build them in.
        $options = @("`"$file`"", '-o', "`"$out`"", '--targetos', 'linux', '--targetarch', 'arm64', '-O', '--codegenopt', 'JitNoInline=1')
        foreach ($folder in $refs) { $options += '-r', "`"$(Join-Path $folder '*.dll')`"" }
        $start = [Diagnostics.ProcessStartInfo]::new($compiler, $options -join ' ')
        $start.UseShellExecute = $false; $start.CreateNoWindow = $true; $start.RedirectStandardOutput = $true; $start.RedirectStandardError = $true
        $process = [Diagnostics.Process]::Start($start)
        $running += @{ Process = $process; File = $file; Out = $out; Text = $process.StandardOutput.ReadToEndAsync(); Error = $process.StandardError.ReadToEndAsync(); Began = Get-Date }
    }
    Start-Sleep -Milliseconds 50
    foreach ($one in $running) {
        if (-not $one.Process.HasExited) {
            if (((Get-Date) - $one.Began).TotalMinutes -gt 5) { $one.Process.Kill(); throw "Took too long: $($one.File)" }
            continue
        }
        if ($one.Process.ExitCode -ne 0 -or -not (Test-Path $one.Out)) { throw "Could not precompile $($one.File): $($one.Text.Result) $($one.Error.Result)" }
        $one.Done = $true
    }
    $running = @($running | Where-Object { -not $_.Done })
}
Write-Host "Precompiled $($Files.Count) files"
