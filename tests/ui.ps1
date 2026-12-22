$ErrorActionPreference="Stop"
Set-Location "$PSScriptRoot\.."
$apmResources = & .\apm-resources.ps1
New-Item -ItemType Directory -Force build | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo @apmResources /define:TEST /codepage:65001 /main:MicLink.WindowsUi /out:build\UiTest.exe /win32manifest:windows\MicLink.manifest /win32icon:build\miclink.ico windows\*.cs tests\WindowsUi.cs
if ($LASTEXITCODE) { throw "UI test build failed" }
& .\build\UiTest.exe
if ($LASTEXITCODE) { throw "UI test failed" }
