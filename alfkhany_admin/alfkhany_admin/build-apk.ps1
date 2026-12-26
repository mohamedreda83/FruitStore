# Builds the release APK of the admin app. Double-click BUILD-APK.bat to run it.
# Anything missing (Flutter, Java, Git, Android tools) is downloaded into one folder, <drive>:\alfkhany-tools,
# from the official sites, and checked against its published checksum. Delete that folder to undo it.
param(
    [string]$ToolsDir,
    [string]$KeyDir = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'alfkhany-app-key'),
    [switch]$NoOpen
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$app = $PSScriptRoot
$sys = "$env:SystemRoot\System32"

$flutterVersion = '3.38.10'
$downloads = @{
    flutter = @{ Url = "https://storage.googleapis.com/flutter_infra_release/releases/stable/windows/flutter_windows_$flutterVersion-stable.zip"
                 Sha = '97e560d028f1b0b414e5f19ac2c4ebf079c001e8a18563a0e940c4d84700d334'; Size = '1.8 GB' }
    java    = @{ Url = 'https://github.com/adoptium/temurin17-binaries/releases/download/jdk-17.0.21.1%2B2/OpenJDK17U-jdk_x64_windows_hotspot_17.0.21.1_2.zip'; Sha = 'eafba0944f777abdc74d5aad16049c9b5a1275b6ce99e2939ba9f7f3e6f08c87'; Size = '190 MB' }
    git     = @{ Url = 'https://github.com/git-for-windows/git/releases/download/v2.56.1.windows.2/MinGit-2.56.1.2-64-bit.zip'
                 Sha = 'e9a9cad9be796c049d2bf709aadb728d85615011675b8e0c67548bda66f30d28'; Size = '50 MB' }
    android = @{ Url = 'https://dl.google.com/android/repository/commandlinetools-win-15859902_latest.zip'
                 Sha = '90ae805d20434428bffcb699c290860f19bb5f66a67e6b330067e3de801fb04a'; Size = '150 MB' }
}

function Write-Step($text) { Write-Host "`n==> $text" -ForegroundColor Cyan }

function Get-Tool($name, $target) {
    $d = $downloads[$name]
    $zip = Join-Path $ToolsDir "$name.zip"
    Write-Host "    Downloading $name ($($d.Size)). If it stops, run the script again and it continues."
    & "$sys\curl.exe" -fL --retry 5 -C - -o $zip $d.Url
    $code = $LASTEXITCODE
    # A complete file makes curl fail to resume, so the checksum decides.
    if (-not (Test-Path $zip)) { throw "Could not download $name. Check the internet connection and try again." }
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $d.Sha) {
        if ($code) { throw "The download of $name did not finish. Run the script again to continue it." }
        Remove-Item $zip
        throw "The downloaded $name file is damaged and was deleted. Run the script again."
    }
    # Unpack next to the target first: a stopped run never leaves a half-ready tool behind.
    $temp = "$target.part"
    if (Test-Path $temp) { Remove-Item $temp -Recurse -Force }
    New-Item -ItemType Directory -Force $temp | Out-Null
    Write-Host "    Unpacking $name..."
    & "$sys\tar.exe" -xf $zip -C $temp
    if ($LASTEXITCODE) { throw "Could not unpack $name. Check the free disk space." }
    $inside = @(Get-ChildItem $temp -Force)
    $from = if ($inside.Count -eq 1 -and $inside[0].PSIsContainer) { $inside[0].FullName } else { $temp }
    New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    # Antivirus can hold new files for a moment
    for ($i = 1; ; $i++) {
        try { Move-Item $from $target; break } catch { if ($i -ge 10) { throw }; Start-Sleep 3 }
    }
    if (Test-Path $temp) { Remove-Item $temp -Recurse -Force }
    Remove-Item $zip
}

function Get-JavaMajor($javaHome) {
    $release = if ($javaHome) { Join-Path $javaHome 'release' }
    if ($release -and (Test-Path $release) -and (Test-Path (Join-Path $javaHome 'bin\keytool.exe')) -and
        ((Get-Content $release -Raw) -match 'JAVA_VERSION="(\d+)')) { return [int]$Matches[1] }
    return 0
}

function Invoke-Flutter([string]$arguments) {
    # cmd joins both output streams, which PowerShell 5 would otherwise report as errors
    & "$sys\cmd.exe" /d /c "`"$flutter`" $arguments 2>&1" | Tee-Object -FilePath $log -Append | Out-Host
    return $LASTEXITCODE
}

try {
    Write-Host 'Alfkhany Admin - release APK' -ForegroundColor Green

    # ---- this folder ----
    if ($app -match '[^\x21-\x7E]') { throw "Move the app folder to a path with English letters and no spaces, for example D:\alfkhany_admin`nNow it is in: $app" }
    if (-not (Test-Path "$app\pubspec.yaml")) { throw 'pubspec.yaml is missing. Extract the whole ZIP first, then run BUILD-APK.bat from the extracted folder.' }
    if (-not (Test-Path "$app\android\app\google-services.json")) { throw 'android\app\google-services.json is missing. Download it from the Firebase console (project settings).' }

    if (-not $ToolsDir) { $ToolsDir = Join-Path ([IO.Path]::GetPathRoot($app)) 'alfkhany-tools' }
    New-Item -ItemType Directory -Force $ToolsDir | Out-Null
    $log = Join-Path $app 'build-log.txt'
    Set-Content $log "Build started $(Get-Date -Format s)" -Encoding UTF8

    $free = [math]::Round(([IO.DriveInfo]([IO.Path]::GetPathRoot($ToolsDir))).AvailableFreeSpace / 1GB)
    if ($free -lt 12 -and -not (Test-Path "$ToolsDir\gradle\caches")) { throw "The first build needs about 12 GB free on $([IO.Path]::GetPathRoot($ToolsDir)). There is $free GB." }

    # ---- tools ----
    Write-Step '1/5 Tools'
    $javaHomes = @("$ToolsDir\java", $env:JAVA_HOME, "$env:ProgramFiles\Android\Android Studio\jbr")
    $java = $javaHomes | Where-Object { $m = Get-JavaMajor $_; $m -ge 17 -and $m -le 21 } | Select-Object -First 1
    if (-not $java) { Get-Tool 'java' "$ToolsDir\java"; $java = "$ToolsDir\java" }
    $env:JAVA_HOME = $java.TrimEnd('\')
    Write-Host "    Java:    $env:JAVA_HOME"

    if (-not (Get-Command git.exe -ErrorAction SilentlyContinue)) {
        if (-not (Test-Path "$ToolsDir\git\cmd\git.exe")) { Get-Tool 'git' "$ToolsDir\git" }
        $env:Path = "$ToolsDir\git\cmd;$env:Path"
    }

    # The project's Gradle files belong to this Flutter version. Another one on the computer is left alone.
    $flutter = "$ToolsDir\flutter\bin\flutter.bat"
    if (-not (Test-Path $flutter)) { Get-Tool 'flutter' "$ToolsDir\flutter" }
    Write-Host "    Flutter: $ToolsDir\flutter"

    $sdk = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, "$env:LOCALAPPDATA\Android\Sdk", "$ToolsDir\android") |
        Where-Object { $_ -and (Test-Path "$_\cmdline-tools\latest\bin\sdkmanager.bat") } | Select-Object -First 1
    if (-not $sdk) { $sdk = "$ToolsDir\android"; Get-Tool 'android' "$sdk\cmdline-tools\latest" }
    $sdk = $sdk.TrimEnd('\')
    Write-Host "    Android: $sdk"
    if (-not (Test-Path "$sdk\licenses\android-sdk-license")) {
        Write-Host '    Google asks you to accept the Android SDK licences. Type y and press Enter for each one.' -ForegroundColor Yellow
        & "$sdk\cmdline-tools\latest\bin\sdkmanager.bat" "--sdk_root=$sdk" --licenses | Out-Host
        if (-not (Test-Path "$sdk\licenses\android-sdk-license")) { throw 'The Android licences were not accepted, so the app cannot be built.' }
    }
    $env:ANDROID_HOME = $sdk
    $env:ANDROID_SDK_ROOT = $sdk
    $env:PUB_CACHE = "$ToolsDir\pub-cache"
    $env:GRADLE_USER_HOME = "$ToolsDir\gradle"

    # ---- signing key ----
    # Android only installs an update signed with the same key, so one copy lives in Documents and is always reused.
    Write-Step '2/5 Signing key'
    $android = "$app\android"
    if ((Test-Path "$KeyDir\release.jks") -and (Test-Path "$KeyDir\key.properties")) {
        Copy-Item "$KeyDir\release.jks", "$KeyDir\key.properties" $android -Force
        Write-Host "    Using the saved key in $KeyDir"
    }
    elseif (Test-Path "$android\key.properties") { Write-Host '    Using the key already in android\key.properties' }
    elseif (Test-Path "$KeyDir\release.jks") { throw "key.properties is missing from $KeyDir. Put it back: without it the key cannot be used." }
    else {
        New-Item -ItemType Directory -Force $KeyDir | Out-Null
        $bytes = New-Object byte[] 24
        $random = [Security.Cryptography.RandomNumberGenerator]::Create(); $random.GetBytes($bytes); $random.Dispose()
        $env:ALFKHANY_KEY_PASS = -join ($bytes | ForEach-Object { $_.ToString('x2') })
        & "$sys\cmd.exe" /d /c "`"$env:JAVA_HOME\bin\keytool.exe`" -genkeypair -keystore `"$KeyDir\release.jks`" -storetype PKCS12 -alias alfkhany -keyalg RSA -keysize 2048 -validity 10950 -dname CN=Alfkhany -storepass:env ALFKHANY_KEY_PASS -keypass:env ALFKHANY_KEY_PASS 2>&1" | Out-Host
        if ($LASTEXITCODE) { throw 'Could not create the signing key.' }
        [IO.File]::WriteAllLines("$KeyDir\key.properties", [string[]]@('storeFile=release.jks', "storePassword=$env:ALFKHANY_KEY_PASS", 'keyAlias=alfkhany', "keyPassword=$env:ALFKHANY_KEY_PASS"))
        $env:ALFKHANY_KEY_PASS = $null
        Copy-Item "$KeyDir\release.jks", "$KeyDir\key.properties" $android -Force
        Write-Host "    New key saved in $KeyDir" -ForegroundColor Yellow
        Write-Host '    Keep a copy of that folder and never share it. Updates need the same key.' -ForegroundColor Yellow
    }

    # ---- build ----
    Push-Location $app
    try {
        Write-Step '3/5 App packages'
        if (Invoke-Flutter 'pub get') { throw 'Could not get the app packages.' }
        Write-Step '4/5 Building (the first time downloads Android libraries and can take long)'
        $apk = "$app\build\app\outputs\flutter-apk\app-release.apk"
        if (Test-Path $apk) { Remove-Item $apk }
        if (Invoke-Flutter 'build apk --release') { throw 'The build failed.' }
        if (-not (Test-Path $apk)) { throw 'The build finished without an APK.' }
    }
    finally { Pop-Location }

    Write-Step '5/5 Done'
    $version = if ((Get-Content "$app\pubspec.yaml" -Raw) -match '(?m)^version:\s*([\d.]+)') { $Matches[1] } else { 'app' }
    New-Item -ItemType Directory -Force "$app\release" | Out-Null
    $out = "$app\release\Alfkhany-Admin-$version.apk"
    Copy-Item $apk $out -Force
    Write-Host "    $out  ($([math]::Round((Get-Item $out).Length / 1MB)) MB)" -ForegroundColor Green
    Write-Host '    Copy it to the phone and open it. If an older copy of the app refuses to update, uninstall it first.'
    if (-not $NoOpen) { Start-Process "$env:SystemRoot\explorer.exe" "/select,`"$out`"" }
    exit 0
}
catch {
    Write-Host "`nSTOPPED: $($_.Exception.Message)" -ForegroundColor Red
    if ($log -and (Test-Path $log)) { Write-Host "Details: $log" }
    exit 1
}
