$ErrorActionPreference = 'Stop'
$out = Join-Path $PSScriptRoot 'bin'
$zip = Join-Path $out 'DiskDelta-v1.0.0-win-x64.zip'
Compress-Archive -LiteralPath (Join-Path $out 'DiskDelta.exe'),(Join-Path $PSScriptRoot 'README.md'),(Join-Path $PSScriptRoot 'VALIDATION.md'),(Join-Path $PSScriptRoot 'LICENSE') -DestinationPath $zip -Force
$lines = @()
foreach ($file in @($zip, (Join-Path $out 'DiskDelta.exe'))) {
 $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
 $lines += $hash + '  ' + [IO.Path]::GetFileName($file)
}
[IO.File]::WriteAllLines((Join-Path $out 'SHA256SUMS.txt'), $lines, [Text.Encoding]::ASCII)
Write-Host ('Package: ' + $zip)
