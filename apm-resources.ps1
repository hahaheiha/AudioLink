# Returns csc resource arguments. No NuGet client or .NET 8 runtime is required.
$ErrorActionPreference="Stop"
$version="1.4.2"
$package="soundflow.extensions.webrtc.apm"
$hash="05BD1FADE1FB810947FF8EEEC97AB1514E8011EAAEEFC64321C4050DFA6DD836"
$cache="$PSScriptRoot\build"
New-Item -ItemType Directory -Force $cache | Out-Null
$path="$cache\$package.$version.nupkg"
if (!(Test-Path -LiteralPath $path)) {
    Invoke-WebRequest -UseBasicParsing "https://api.nuget.org/v3-flatcontainer/$package/$version/$package.$version.nupkg" -OutFile $path
}
if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $hash) {
    throw "WebRTC APM package hash mismatch: $path"
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead($path)
try {
    foreach ($arch in 'x86','x64') {
        $file="$cache\apm.$arch.gz"
        $inputStream=$archive.GetEntry("runtimes/win-$arch/native/webrtc-apm.dll").Open()
        try {
            $compressed=[IO.Compression.GZipStream]::new([IO.File]::Create($file),[IO.Compression.CompressionMode]::Compress)
            try { $inputStream.CopyTo($compressed) } finally { $compressed.Dispose() }
        } finally { $inputStream.Dispose() }
        "/resource:$file,apm.$arch"
    }
} finally { $archive.Dispose() }
"/resource:$PSScriptRoot\THIRD-PARTY-NOTICES.txt,THIRD-PARTY-NOTICES.txt"
