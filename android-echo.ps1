# Cross-compile a small JNI bridge. Only the verified APM and libc++ libraries
# from these archives are shipped. No Android NDK or Gradle installation required.
param([string]$Work,[string]$Jdk)
$ErrorActionPreference="Stop"
$zig=".tools\zig-windows-x86_64-0.13.0\zig.exe"
if (!(Test-Path -LiteralPath $zig)) { throw "Extract Zig 0.13.0 for Windows x64 into .tools first (see README)." }
$runtime="build\fbjni-0.7.0.aar"
if (!(Test-Path -LiteralPath $runtime)) {
    Invoke-WebRequest -UseBasicParsing "https://repo.maven.apache.org/maven2/com/facebook/fbjni/fbjni/0.7.0/fbjni-0.7.0.aar" -OutFile $runtime
}
if ((Get-FileHash $runtime).Hash -ne "7E319AE110AC5E5EF18904170AEA5C3E753E915D196699D7FD39D36C8E1DFE36") { throw "libc++ archive hash mismatch" }
# apm-resources.ps1 verified the same package before the Windows build.
$apm=[IO.Compression.ZipFile]::OpenRead("$PSScriptRoot\build\soundflow.extensions.webrtc.apm.1.4.2.nupkg")
$cpp=[IO.Compression.ZipFile]::OpenRead((Resolve-Path $runtime).Path)
try {
    foreach ($abi in "arm64-v8a","x86_64") {
        $arm=$abi -eq "arm64-v8a"
        $platform=if ($arm) {"arm64"} else {"x64"}
        $target=if ($arm) {"aarch64-linux-musl"} else {"x86_64-linux-musl"}
        $dir="$Work\assets\echo\$abi"
        New-Item -ItemType Directory -Force $dir | Out-Null
        $lib="$dir\libwebrtc-audio-processing-2.so"
        [IO.Compression.ZipFileExtensions]::ExtractToFile($apm.GetEntry("runtimes/android-$platform/native/libwebrtc-apm.so"),$lib)
        [IO.Compression.ZipFileExtensions]::ExtractToFile($cpp.GetEntry("jni/$abi/libc++_shared.so"),"$dir\libc++_shared.so")
        # Compile only a freestanding ELF object. No musl runtime is linked.
        & $zig cc -target $target -O2 -fPIC -fno-stack-protector -fno-sanitize=all -Wall -Werror -Iandroid/native "-I$Jdk\include" -c android/native/echo.c -o "$Work\$abi.o"
        if ($LASTEXITCODE) { throw "JNI compile failed for $abi" }
        & $zig ld.lld -shared --no-undefined --allow-shlib-undefined -z max-page-size=16384 -z now -soname libphoneecho.so "$Work\$abi.o" $lib -o "$dir\libphoneecho.so"
        if ($LASTEXITCODE) { throw "JNI link failed for $abi" }
    }
} finally { $apm.Dispose(); $cpp.Dispose() }
Copy-Item THIRD-PARTY-NOTICES.txt "$Work\assets"
Copy-Item android/native/LICENSE-libcxx.txt "$Work\assets"
