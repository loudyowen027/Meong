# Builds Meong.exe and its installer Meong-Setup.exe with the C# compiler that ships with Windows. No downloads needed.
param([string]$Out = (Join-Path $PSScriptRoot 'app'))
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 "/out:$Out\Meong.exe" "/win32manifest:$PSScriptRoot\app.manifest" "/win32icon:$PSScriptRoot\Meong.ico" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build gagal' }
'<?xml version="1.0"?><configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup><runtime><gcConcurrent enabled="false"/></runtime></configuration>' | Set-Content -Encoding utf8 "$Out\Meong.exe.config"
& $csc /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 "/out:$Out\Meong-Setup.exe" "/win32manifest:$PSScriptRoot\app.manifest" "/win32icon:$PSScriptRoot\Meong.ico" "/resource:$Out\Meong.exe,app" "/resource:$Out\Meong.exe.config,config" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$PSScriptRoot\installer\Setup.cs" "$PSScriptRoot\src\Version.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build installer gagal' }
"OK: $Out\Meong.exe, $Out\Meong-Setup.exe"
