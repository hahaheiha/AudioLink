param([string]$Jdk = $env:JAVA_HOME)
$ErrorActionPreference="Stop"
Set-Location "$PSScriptRoot\.."
$apmResources = & .\apm-resources.ps1
if (!$Jdk) { $Jdk="$env:ProgramFiles\Java\jdk-17" }
New-Item -ItemType Directory -Force build\test | Out-Null
& "$Jdk\bin\javac.exe" --release 8 -encoding UTF-8 -d build/test android/src/io/miclink/Link.java android/src/io/miclink/LocalNetworks.java android/src/io/miclink/Transport.java android/src/io/miclink/Lang.java tests/LanguageTest.java tests/ClientTest.java tests/ListeningClient.java
if ($LASTEXITCODE) { throw "javac failed" }
& "$Jdk\bin\java.exe" -cp build/test io.miclink.LanguageTest
if ($LASTEXITCODE) { throw "Language test failed" }
foreach ($test in "UsbTest","SpeechTest","MicJitter","Loopback","Interop","Speaker","Downlink") {
    if (Get-NetTCPConnection -LocalPort 43961 -State Established -ErrorAction SilentlyContinue) {
        throw "An active AudioLink connection was detected. Disconnect before using VB-CABLE for tests."
    }
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo @apmResources /define:TEST /codepage:65001 "/out:build\$test.exe" windows\Audio.cs windows\LoopbackSource.cs windows\EndpointVolume.cs windows\Receiver.cs windows\ConnectionRequest.cs windows\UsbBridge.cs windows\Speech.cs windows\WebRtcApm.cs windows\Lang.cs "tests\$test.cs"
    if ($LASTEXITCODE) { throw "csc failed" }
    & ".\build\$test.exe" "$Jdk\bin\java.exe"
    if ($LASTEXITCODE) { throw "$test failed" }
}
