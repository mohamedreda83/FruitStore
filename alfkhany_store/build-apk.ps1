# Builds the release APK of the customer app. Double-click BUILD-APK.bat to run it.
# Needs Java 17 and Google's Android build tools. What is missing is downloaded into <drive>:\alfkhany-tools
# from the official sites (about 400 MB). Delete that folder to undo it.
param(
    [string]$ToolsDir,
    [string]$KeyDir = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'alfkhany-store-key'),
    [switch]$NoOpen
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$app = $PSScriptRoot
$sys = "$env:SystemRoot\System32"
$buildTools = '34.0.0'; $platform = 'android-34'; $minSdk = 24; $targetSdk = 34

$downloads = @{
    java    = @{ Url = 'https://github.com/adoptium/temurin17-binaries/releases/download/jdk-17.0.21.1%2B2/OpenJDK17U-jdk_x64_windows_hotspot_17.0.21.1_2.zip'
                 Sha = 'eafba0944f777abdc74d5aad16049c9b5a1275b6ce99e2939ba9f7f3e6f08c87'; Size = '190 MB' }
    android = @{ Url = 'https://dl.google.com/android/repository/commandlinetools-win-15859902_latest.zip'
                 Sha = '90ae805d20434428bffcb699c290860f19bb5f66a67e6b330067e3de801fb04a'; Size = '150 MB' }
}

function Write-Step($text) { Write-Host "`n==> $text" -ForegroundColor Cyan }

function Get-Tool($name, $target) {
    $d = $downloads[$name]
    New-Item -ItemType Directory -Force $ToolsDir | Out-Null
    $zip = Join-Path $ToolsDir "$name.zip"
    Write-Host "    Downloading $name ($($d.Size)). If it stops, run the script again and it continues."
    & "$sys\curl.exe" -fL --retry 5 -C - -o $zip $d.Url
    $code = $LASTEXITCODE
    if (-not (Test-Path $zip)) { throw "Could not download $name. Check the internet connection and try again." }
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $d.Sha) {
        if ($code) { throw "The download of $name did not finish. Run the script again to continue it." }
        Remove-Item $zip
        throw "The downloaded $name file is damaged and was deleted. Run the script again."
    }
    $temp = "$target.part"
    if (Test-Path $temp) { Remove-Item $temp -Recurse -Force }
    New-Item -ItemType Directory -Force $temp | Out-Null
    & "$sys\tar.exe" -xf $zip -C $temp
    if ($LASTEXITCODE) { throw "Could not unpack $name. Check the free disk space." }
    $inside = @(Get-ChildItem $temp -Force)
    $from = if ($inside.Count -eq 1 -and $inside[0].PSIsContainer) { $inside[0].FullName } else { $temp }
    New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
    for ($i = 1; ; $i++) {
        try { Move-Item $from $target; break } catch { if ($i -ge 10) { throw }; Start-Sleep 3 }
    }
    if (Test-Path $temp) { Remove-Item $temp -Recurse -Force }
    Remove-Item $zip
}

function Get-JavaMajor($javaHome) {
    $release = if ($javaHome) { Join-Path $javaHome 'release' }
    if ($release -and (Test-Path $release) -and (Test-Path (Join-Path $javaHome 'bin\javac.exe')) -and
        ((Get-Content $release -Raw) -match 'JAVA_VERSION="(\d+)')) { return [int]$Matches[1] }
    return 0
}

function Test-Sdk($path) { $path -and (Test-Path "$path\build-tools\$buildTools\aapt2.exe") -and (Test-Path "$path\platforms\$platform\android.jar") }

function Invoke-Tool([string]$what, [string]$exe, [string[]]$arguments) {
    # Programs write notes to the error stream; only the exit code says whether they failed
    $ErrorActionPreference = 'Continue'
    & $exe $arguments 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath $log -Append | Out-Host
    if ($LASTEXITCODE) { throw "$what failed." }
}

try {
    Write-Host 'Alfkhany Store - release APK' -ForegroundColor Green
    if ($app -match '[^\x20-\x7E]') { throw "Move the app folder to a path with English letters, for example D:\alfkhany_store`nNow it is in: $app" }
    if (-not (Test-Path "$app\AndroidManifest.xml")) { throw 'AndroidManifest.xml is missing. Extract the whole ZIP first, then run BUILD-APK.bat from the extracted folder.' }
    if (-not $ToolsDir) { $ToolsDir = Join-Path ([IO.Path]::GetPathRoot($app)) 'alfkhany-tools' }
    $log = Join-Path $app 'build-log.txt'
    Set-Content $log "Build started $(Get-Date -Format s)" -Encoding UTF8

    # ---- game files ----
    # Inside the project the site's copy is the original; the ZIP carries its own copy.
    $site = Join-Path (Split-Path $app) 'wwwroot'
    if (Test-Path "$site\game\index.html") {
        if (Test-Path "$app\assets\game") { Remove-Item "$app\assets\game" -Recurse -Force }
        New-Item -ItemType Directory -Force "$app\assets" | Out-Null
        Copy-Item "$site\game" "$app\assets\game" -Recurse
        Copy-Item "$site\icons\icon-192x192.png" "$app\assets\game\icon.png"
    }
    if (-not (Test-Path "$app\assets\game\index.html")) { throw 'The game files (assets\game) are missing. Extract the whole ZIP again.' }

    $v = @{}
    Get-Content "$app\version.properties" | Where-Object { $_ -match '^\s*(\w+)\s*=\s*(.+?)\s*$' } | ForEach-Object { $null = $_ -match '^\s*(\w+)\s*=\s*(.+?)\s*$'; $v[$Matches[1]] = $Matches[2] }
    if ($v.versionCode -notmatch '^\d{1,9}$' -or $v.versionName -notmatch '^[\d.]+$') { throw 'version.properties needs versionCode (a whole number) and versionName (such as 1.0.1).' }

    # ---- tools ----
    Write-Step '1/4 Tools'
    $java = @("$ToolsDir\java", $env:JAVA_HOME, "$env:ProgramFiles\Android\Android Studio\jbr") + @(Get-ChildItem "$env:ProgramFiles\Eclipse Adoptium", "$env:ProgramFiles\Java", "$env:ProgramFiles\Microsoft" -Directory -ErrorAction SilentlyContinue | ForEach-Object FullName) |
        Where-Object { $m = Get-JavaMajor $_; $m -ge 17 -and $m -le 21 } | Select-Object -First 1
    if (-not $java) { Get-Tool 'java' "$ToolsDir\java"; $java = "$ToolsDir\java" }
    $java = $java.TrimEnd('\'); $env:JAVA_HOME = $java
    Write-Host "    Java:    $java"

    $sdks = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, "$env:LOCALAPPDATA\Android\Sdk", 'C:\Android', "$ToolsDir\android") | Where-Object { $_ }
    $sdk = $sdks | Where-Object { Test-Sdk $_ } | Select-Object -First 1
    if (-not $sdk) {
        $sdk = "$ToolsDir\android"; $manager = "$sdk\cmdline-tools\latest\bin\sdkmanager.bat"
        if (-not (Test-Path $manager)) { Get-Tool 'android' "$sdk\cmdline-tools\latest" }
        Write-Host '    Google may ask you to accept the Android SDK licence. Type y and press Enter.' -ForegroundColor Yellow
        & $manager "--sdk_root=$sdk" "platforms;$platform" "build-tools;$buildTools" | Out-Host
        if (-not (Test-Sdk $sdk)) { throw 'The Android tools were not installed. Accept the licence and check the internet connection, then run the script again.' }
    }
    $sdk = $sdk.TrimEnd('\')
    Write-Host "    Android: $sdk"
    $bt = "$sdk\build-tools\$buildTools"; $jar = "$sdk\platforms\$platform\android.jar"

    # ---- signing key ----
    # Android only installs an update signed with the same key, so one copy lives in Documents and is always reused.
    Write-Step '2/4 Signing key'
    $store = "$KeyDir\release.p12"; $passFile = "$KeyDir\password.txt"
    if ((Test-Path $store) -and (Test-Path $passFile)) { Write-Host "    Using the saved key in $KeyDir" }
    elseif ((Test-Path $store) -or (Test-Path $passFile)) { throw "$KeyDir needs both release.p12 and password.txt. Put the missing file back from your copy: without it customers cannot update the app." }
    else {
        New-Item -ItemType Directory -Force $KeyDir | Out-Null
        $bytes = New-Object byte[] 24
        $random = [Security.Cryptography.RandomNumberGenerator]::Create(); $random.GetBytes($bytes); $random.Dispose()
        $env:ALFKHANY_KEY_PASS = -join ($bytes | ForEach-Object { $_.ToString('x2') })
        Invoke-Tool 'Creating the signing key' "$java\bin\keytool.exe" @('-genkeypair', '-keystore', $store, '-storetype', 'PKCS12', '-alias', 'alfkhany', '-keyalg', 'RSA', '-keysize', '3072', '-validity', '10950', '-dname', 'CN=Alfkhany', '-storepass:env', 'ALFKHANY_KEY_PASS')
        [IO.File]::WriteAllText($passFile, $env:ALFKHANY_KEY_PASS)
        Write-Host "    New key saved in $KeyDir" -ForegroundColor Yellow
        Write-Host '    Keep a copy of that folder and never share it. Updates need the same key.' -ForegroundColor Yellow
    }
    $env:ALFKHANY_KEY_PASS = [IO.File]::ReadAllText($passFile).Trim()

    # ---- build ----
    Write-Step '3/4 Building'
    $b = "$app\build"
    if (Test-Path $b) { Remove-Item $b -Recurse -Force }
    New-Item -ItemType Directory -Force "$b\classes", "$b\gen", "$b\dex" | Out-Null
    Invoke-Tool 'Reading the pictures and texts' "$bt\aapt2.exe" @('compile', '--dir', "$app\res", '-o', "$b\res.zip")
    Invoke-Tool 'Packing the resources' "$bt\aapt2.exe" @('link', '-I', $jar, '--manifest', "$app\AndroidManifest.xml", '-A', "$app\assets", '--java', "$b\gen", '--min-sdk-version', "$minSdk", '--target-sdk-version', "$targetSdk",
        '--version-code', $v.versionCode, '--version-name', $v.versionName, '-o', "$b\app.apk", "$b\res.zip")
    $sources = @(Get-ChildItem "$app\src", "$b\gen" -Recurse -Filter *.java | ForEach-Object FullName)
    Invoke-Tool 'Compiling' "$java\bin\javac.exe" (@('-encoding', 'UTF-8', '-source', '11', '-target', '11', '-Xlint:-options', '-nowarn', '-classpath', $jar, '-d', "$b\classes") + $sources)
    $classes = @(Get-ChildItem "$b\classes" -Recurse -Filter *.class | ForEach-Object FullName)
    Invoke-Tool 'Converting for Android' "$java\bin\java.exe" (@('-cp', "$bt\lib\d8.jar", 'com.android.tools.r8.D8', '--release', '--min-api', "$minSdk", '--lib', $jar, '--output', "$b\dex") + $classes)
    Push-Location "$b\dex"
    try { Invoke-Tool 'Adding the code' "$bt\aapt.exe" @('add', "$b\app.apk", 'classes.dex') } finally { Pop-Location }
    Invoke-Tool 'Aligning' "$bt\zipalign.exe" @('-f', '-p', '4', "$b\app.apk", "$b\aligned.apk")
    New-Item -ItemType Directory -Force "$app\release" | Out-Null
    $out = "$app\release\Alfkhany-$($v.versionName).apk"
    Invoke-Tool 'Signing' "$java\bin\java.exe" @('-jar', "$bt\lib\apksigner.jar", 'sign', '--ks', $store, '--ks-key-alias', 'alfkhany', '--ks-pass', 'env:ALFKHANY_KEY_PASS', '--v4-signing-enabled', 'false', '--out', $out, "$b\aligned.apk")
    Invoke-Tool 'Checking the signature' "$java\bin\java.exe" @('-jar', "$bt\lib\apksigner.jar", 'verify', '--min-sdk-version', "$minSdk", $out)

    Write-Step '4/4 Done'
    Write-Host "    $out  ($([math]::Round((Get-Item $out).Length / 1MB, 1)) MB)" -ForegroundColor Green
    Write-Host '    Try it on your phone first, then upload it in the admin panel: Settings > App.'
    if (-not $NoOpen) { Start-Process "$env:SystemRoot\explorer.exe" "/select,`"$out`"" }
    exit 0
}
catch {
    Write-Host "`nSTOPPED: $($_.Exception.Message)" -ForegroundColor Red
    if ($log -and (Test-Path $log)) { Write-Host "Details: $log" }
    exit 1
}
finally { $env:ALFKHANY_KEY_PASS = $null }
