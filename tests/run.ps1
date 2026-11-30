$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$outputDir = Join-Path $root 'test-results'
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
$runner = Join-Path $outputDir 'SmokeTests.exe'
& $compiler /nologo /target:exe /main:SmokeTests /utf8output "/out:$runner" "/win32manifest:$root\src\app.manifest" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Xml.dll "$root\src\LittleCapture.cs" "$root\src\Appearance.cs" "$root\src\CaptureHistory.cs" "$PSScriptRoot\SmokeTests.cs"
if ($LASTEXITCODE -ne 0) { throw '测试编译失败。' }
& $runner
if ($LASTEXITCODE -ne 0) { throw '测试失败。' }
