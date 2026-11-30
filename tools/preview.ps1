param([switch]$English)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output = Join-Path $root 'test-results'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$runner = Join-Path $output 'RenderPreview.exe'
& $compiler /nologo /target:exe /main:RenderPreview "/out:$runner" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Xml.dll "$root\src\LittleCapture.cs" "$root\src\Appearance.cs" "$root\src\CaptureHistory.cs" "$PSScriptRoot\RenderPreview.cs"
if ($LASTEXITCODE -ne 0) { throw '预览编译失败。' }
$previewArgs = @((Join-Path $root 'design'))
if ($English) { $previewArgs += '--english' }
& $runner @previewArgs
if ($LASTEXITCODE -ne 0) { throw '预览生成失败。' }
