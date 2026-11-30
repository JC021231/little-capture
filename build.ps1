$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw '需要 Windows 自带的 .NET Framework 4.x。' }
$output = Join-Path $PSScriptRoot 'Little Capture.exe'
& $compiler /nologo /target:winexe /platform:anycpu /optimize+ /utf8output "/out:$output" "/win32manifest:$PSScriptRoot\src\app.manifest" "/win32icon:$PSScriptRoot\design\app.ico" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Xml.dll "$PSScriptRoot\src\LittleCapture.cs" "$PSScriptRoot\src\Appearance.cs" "$PSScriptRoot\src\CaptureHistory.cs"
if ($LASTEXITCODE -ne 0) { throw '编译失败。' }
Write-Output "已生成：$output"
