param([Parameter(Mandatory=$true)][string]$Device)
$ErrorActionPreference="Stop"
Set-Location "$PSScriptRoot\.."
if (Get-NetTCPConnection -LocalPort 43961 -State Established -ErrorAction SilentlyContinue) {
    throw 'An active MicLink connection was detected. End it before running this test.'
}
New-Item -ItemType Directory -Force build | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /define:TEST /codepage:65001 /out:build\LocalPlaybackTest.exe windows\Audio.cs windows\LoopbackSource.cs windows\EndpointVolume.cs windows\Receiver.cs tests\LocalPlayback.cs
if ($LASTEXITCODE) { throw "Local playback test build failed" }
& .\build\LocalPlaybackTest.exe $Device
if ($LASTEXITCODE) { throw "Local playback test failed" }
