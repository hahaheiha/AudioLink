param(
    [switch]$WindowsOnly,
    [string]$AndroidJar = ".tools\android-35\android.jar",
    [string]$BuildTools = ".tools\android-15",
    [string]$Jdk = $env:JAVA_HOME,
    [switch]$AndroidOnly
)
$ErrorActionPreference="Stop"
if ($WindowsOnly -and $AndroidOnly) { throw "Choose only one build target." }
Set-Location $PSScriptRoot
function Invoke-Checked {
    param([string]$Tool, [string[]]$Arguments)
    & $Tool @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Tool failed ($LASTEXITCODE)" }
}
$dist="dist\1.8.3"
New-Item -ItemType Directory -Force build,$dist | Out-Null
Add-Type -AssemblyName System.Drawing
$bitmap=[Drawing.Bitmap]::new(64,64)
$graphics=[Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode="AntiAlias"
$bg=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(20,36,58))
$graphics.FillEllipse($bg,0,0,64,64)
$pen=[Drawing.Pen]::new([Drawing.Color]::FromArgb(84,230,188),5)
$pen.StartCap=$pen.EndCap="Round"
foreach($i in 0..4) {
    $h=@(4,12,19,9,4)[$i]
    $graphics.DrawLine($pen,14+9*$i,32-$h,14+9*$i,32+$h)
}
$icon=[Drawing.Icon]::FromHandle($bitmap.GetHicon())
$file=[IO.File]::Create("$PSScriptRoot\build\miclink.ico")
$icon.Save($file)
$file.Dispose()
$icon.Dispose()
$pen.Dispose()
$bg.Dispose()
$graphics.Dispose()
$bitmap.Dispose()
Copy-Item -LiteralPath THIRD-PARTY-NOTICES.txt -Destination $dist
$apmResources = & .\apm-resources.ps1
if (!$AndroidOnly) {
    Invoke-Checked "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" (@(
        "/nologo","/codepage:65001","/target:winexe","/optimize+","/out:$dist\AudioLink.exe","/win32manifest:windows\MicLink.manifest",
        "/win32icon:build\miclink.ico","windows\*.cs")+$apmResources)
}
if ($WindowsOnly) { return }
if (!$Jdk) { $Jdk="$env:ProgramFiles\Java\jdk-17" }
$env:JAVA_HOME=$Jdk
if (!(Test-Path "$Jdk\bin\javac.exe")) { throw "Supply -Jdk with your JDK 17 path" }
if (!(Test-Path $AndroidJar) -or !(Test-Path "$BuildTools\aapt2.exe")) { throw "Supply -AndroidJar and -BuildTools for Android SDK 35" }
$work="build\apk-"+[guid]::NewGuid().ToString("N")
New-Item -ItemType Directory -Force "$work\gen","$work\classes","$work\dex" | Out-Null
& .\android-echo.ps1 -Work $work -Jdk $Jdk
Invoke-Checked "$BuildTools\aapt2.exe" @("compile","--dir","android\res","-o","$work\res.zip")
Invoke-Checked "$BuildTools\aapt2.exe" @("link","-I",$AndroidJar,"--manifest","android\AndroidManifest.xml",
    "--java","$work\gen","-o","$work\unsigned.apk","$work\res.zip")
$sources=(Get-ChildItem android\src,"$work\gen" -Filter *.java -Recurse).FullName
Invoke-Checked "$Jdk\bin\javac.exe" (@("--release","8","-encoding","UTF-8","-classpath",$AndroidJar,"-d","$work\classes")+$sources)
Invoke-Checked "$Jdk\bin\jar.exe" @("cf","$work\source.jar","-C","$work\classes",".")
Invoke-Checked "$Jdk\bin\java.exe" @("-cp","$BuildTools\lib\d8.jar","com.android.tools.r8.D8",
    "--release","--lib",$AndroidJar,"--min-api","26","--output","$work\dex","$work\source.jar")
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::Open("$PSScriptRoot\$work\unsigned.apk","Update")
try {
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,"$PSScriptRoot\$work\dex\classes.dex","classes.dex") | Out-Null
    # Windows aapt2 can preserve backslashes in nested assets. Android needs /.
    $root=(Get-Item "$work\assets").FullName
    foreach ($asset in Get-ChildItem -LiteralPath $root -File -Recurse) {
        $entry="assets/"+$asset.FullName.Substring($root.Length+1).Replace('\','/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$asset.FullName,$entry) | Out-Null
    }
}
finally { $archive.Dispose() }
Invoke-Checked "$BuildTools\zipalign.exe" @("-f","4","$work\unsigned.apk","$work\aligned.apk")
New-Item -ItemType Directory -Force .tools | Out-Null
$key=".tools\miclink-local.p12"
$secret=".tools\miclink-local.pass"
if (!(Test-Path $key)) {
    $random=New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($random)
    [IO.File]::WriteAllText("$PSScriptRoot\$secret",[Convert]::ToBase64String($random))
    Invoke-Checked "$Jdk\bin\keytool.exe" @("-genkeypair","-keystore",$key,"-storepass:file",$secret,
        "-alias","miclink","-keyalg","RSA","-keysize","3072","-validity","10000","-dname","CN=MicLink Local Build")
}
Invoke-Checked "$Jdk\bin\java.exe" @("-jar","$BuildTools\lib\apksigner.jar","sign","--ks",$key,"--ks-pass",
    "file:$secret","--v4-signing-enabled","false","--out","$dist\AudioLink.apk","$work\aligned.apk")
Invoke-Checked "$Jdk\bin\java.exe" @("-jar","$BuildTools\lib\apksigner.jar","verify","--verbose","$dist\AudioLink.apk")
Invoke-Checked "$BuildTools\zipalign.exe" @("-c","4","$dist\AudioLink.apk")
$signed=[IO.Compression.ZipFile]::OpenRead((Get-Item "$dist\AudioLink.apk").FullName)
try {
    foreach ($abi in 'arm64-v8a','x86_64') {
        foreach ($lib in 'libphoneecho','libwebrtc-audio-processing-2','libc++_shared') {
            $entry="assets/echo/$abi/$lib.so"
            if ($signed.GetEntry($entry).Length -le 0) { throw "Missing APK asset $entry" }
        }
    }
} finally { $signed.Dispose() }
Get-ChildItem $dist | Select-Object Name,Length
