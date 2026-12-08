param([switch]$Test, [string]$LargeData)
$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.8 x64 compiler is required.' }
$out = Join-Path $project 'bin'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$refs = @('/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Runtime.Serialization.dll', '/r:System.Core.dll')
& $compiler /nologo /optimize+ /codepage:65001 /target:winexe /platform:x64 ('/win32manifest:' + (Join-Path $project 'app.manifest')) ('/out:' + (Join-Path $out 'DiskDelta.exe')) $refs (Join-Path $project 'Core.cs') (Join-Path $project 'Overview.cs') (Join-Path $project 'MainForm.cs') (Join-Path $project 'Program.cs')
if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed.' }
if ($Test) {
 & $compiler /nologo /optimize+ /codepage:65001 /target:exe /platform:x64 ('/out:' + (Join-Path $out 'DiskDelta.Tests.exe')) $refs (Join-Path $project 'Core.cs') (Join-Path $project 'Tests.cs')
 if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
 & (Join-Path $out 'DiskDelta.Tests.exe') (Join-Path $project 'test-output')
 if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
 & $compiler /nologo /optimize+ /codepage:65001 /target:exe /platform:x64 ('/out:' + (Join-Path $out 'DiskDelta.UiTests.exe')) $refs (Join-Path $project 'Core.cs') (Join-Path $project 'Overview.cs') (Join-Path $project 'MainForm.cs') (Join-Path $project 'UiTests.cs')
 if ($LASTEXITCODE -ne 0) { throw 'UI test compilation failed.' }
 & (Join-Path $out 'DiskDelta.UiTests.exe') (Join-Path $project 'test-output')
 if ($LASTEXITCODE -ne 0) { throw 'GUI tests failed.' }
}
Write-Host ('Built: ' + (Join-Path $out 'DiskDelta.exe'))
if ($LargeData) {
 & $compiler /nologo /optimize+ /codepage:65001 /target:exe /platform:x64 ('/out:' + (Join-Path $out 'DiskDelta.LargeUiTests.exe')) $refs (Join-Path $project 'Core.cs') (Join-Path $project 'Overview.cs') (Join-Path $project 'MainForm.cs') (Join-Path $project 'LargeUiTests.cs')
 if ($LASTEXITCODE -ne 0) { throw 'Large GUI test compilation failed.' }
 & (Join-Path $out 'DiskDelta.LargeUiTests.exe') $LargeData (Join-Path $project 'test-output\large-ui-screenshot.png')
 if ($LASTEXITCODE -ne 0) { throw 'Large GUI test failed.' }
}
