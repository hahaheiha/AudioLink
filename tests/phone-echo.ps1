param([string]$Jdk=$env:JAVA_HOME)
Set-Location "$PSScriptRoot\.."
$ErrorActionPreference='Stop'
$zig=".tools\zig-windows-x86_64-0.13.0\zig.exe"
if (!$Jdk) { $Jdk="$env:ProgramFiles\Java\jdk-17" }
New-Item -ItemType Directory -Force build\test | Out-Null
$functions=[regex]::Matches((Get-Content android/native/echo.c -Raw),'extern [^;]*?(webrtc_apm_\w+)\(') | ForEach-Object {$_.Groups[1].Value}
@("LIBRARY webrtc-apm.dll","EXPORTS")+$functions | Set-Content -Encoding ascii build/test/webrtc.def
& $zig dlltool -m i386:x86-64 -D webrtc-apm.dll -d build/test/webrtc.def -l build/test/webrtc.lib
if($LASTEXITCODE){throw "dlltool failed"}
& $zig cc -target x86_64-windows-gnu -O2 -fno-sanitize=all -fno-stack-protector "-I$jdk\include" "-I$jdk\include\win32" -c android/native/echo.c -o build/test/echo.obj
if($LASTEXITCODE){throw "cc failed"}
& $zig lld-link -dll -noentry -out:build/test/phoneecho.dll build/test/echo.obj build/test/webrtc.lib
if($LASTEXITCODE){throw "link failed"}
$null=& .\apm-resources.ps1
$archive=[IO.Compression.ZipFile]::OpenRead((Get-Item build\soundflow.extensions.webrtc.apm.1.4.2.nupkg).FullName)
try {
    [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('runtimes/win-x64/native/webrtc-apm.dll'),"$PSScriptRoot\..\build\test\webrtc-apm.dll",$true)
} finally { $archive.Dispose() }
& "$Jdk\bin\javac.exe" --release 8 -encoding UTF-8 -d build/test android/src/io/miclink/Link.java android/src/io/miclink/LocalNetworks.java android/src/io/miclink/Transport.java android/src/io/miclink/PhoneEcho.java tests/PhoneEchoTest.java
if ($LASTEXITCODE) { throw "javac failed" }
& "$Jdk\bin\java.exe" -cp build/test io.miclink.PhoneEchoTest
if ($LASTEXITCODE) { throw "Echo test failed" }
