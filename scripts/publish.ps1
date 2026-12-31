$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$windowsProject = Join-Path $root "src\MembershipManager\MembershipManager.csproj"
$desktopProject = Join-Path $root "src\MembershipManager.Desktop\MembershipManager.Desktop.csproj"
$publishRoot = Join-Path $root "publish"
$version = "1.5.6"

function Publish-Project([string]$project, [string]$rid, [string]$output, [bool]$singleFile) {
    if (Test-Path $output) {
        Remove-Item $output -Recurse -Force
    }
    New-Item -ItemType Directory -Path $output | Out-Null
    $singleFileValue = if ($singleFile) { "true" } else { "false" }
    dotnet publish $project -c Release -r $rid --self-contained true `
        -p:PublishSingleFile=$singleFileValue `
        -p:IncludeNativeLibrariesForSelfExtract=$singleFileValue `
        -p:UseAppHost=true `
        -o $output
    if ($LASTEXITCODE -ne 0) {
        throw "Publish failed for $rid"
    }
}

function New-MacApp([string]$publishDir, [string]$appDir) {
    if (Test-Path $appDir) {
        Remove-Item $appDir -Recurse -Force
    }
    $macOs = Join-Path $appDir "Contents\MacOS"
    $resources = Join-Path $appDir "Contents\Resources"
    New-Item -ItemType Directory -Path $macOs | Out-Null
    New-Item -ItemType Directory -Path $resources | Out-Null
    Copy-Item (Join-Path $publishDir "*") $macOs -Recurse -Force
    Copy-Item (Join-Path $root "src\MembershipManager\Assets\app.icns") (Join-Path $resources "app.icns") -Force
    $plist = @"
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key>
  <string>VFW Post Manager</string>
  <key>CFBundleDisplayName</key>
  <string>VFW Post Manager</string>
  <key>CFBundleIdentifier</key>
  <string>org.vfw.post2480.membership</string>
  <key>CFBundleVersion</key>
  <string>$version</string>
  <key>CFBundleShortVersionString</key>
  <string>$version</string>
  <key>CFBundleExecutable</key>
  <string>PostManager</string>
  <key>CFBundleIconFile</key>
  <string>app</string>
  <key>CFBundlePackageType</key>
  <string>APPL</string>
  <key>LSMinimumSystemVersion</key>
  <string>11.0</string>
  <key>NSHighResolutionCapable</key>
  <true/>
</dict>
</plist>
"@
    Set-Content -Path (Join-Path $appDir "Contents\Info.plist") -Value $plist -Encoding utf8
}

function New-DebPackage([string]$linuxPublishDir, [string]$debPath) {
    $stage = Join-Path $publishRoot "deb-stage"
    if (Test-Path $stage) {
        Remove-Item $stage -Recurse -Force
    }
    $opt = Join-Path $stage "opt\vfw-post-manager"
    $bin = Join-Path $stage "usr\bin"
    $apps = Join-Path $stage "usr\share\applications"
    $icons = Join-Path $stage "usr\share\icons\hicolor\256x256\apps"
    $debian = Join-Path $stage "DEBIAN"
    New-Item -ItemType Directory -Path $opt, $bin, $apps, $icons, $debian | Out-Null
    Copy-Item (Join-Path $linuxPublishDir "*") $opt -Recurse -Force
    Copy-Item (Join-Path $root "src\MembershipManager\Assets\app-256.png") (Join-Path $icons "vfw-post-manager.png") -Force
    Copy-Item (Join-Path $root "src\MembershipManager\Assets\app-256.png") (Join-Path $opt "vfw-post-manager.png") -Force
    $launcher = "#!/bin/sh`nexec /opt/vfw-post-manager/PostManager `"`$@`"`n"
    [System.IO.File]::WriteAllText((Join-Path $bin "vfw-post-manager"), $launcher)
    $desktop = "[Desktop Entry]`nName=VFW Post Manager`nComment=Local VFW post membership and canteen records`nExec=/opt/vfw-post-manager/PostManager`nIcon=vfw-post-manager`nTerminal=false`nType=Application`nCategories=Office;`n"
    [System.IO.File]::WriteAllText((Join-Path $apps "vfw-post-manager.desktop"), $desktop)
    $control = "Package: vfw-post-manager`nVersion: $version`nSection: utils`nPriority: optional`nArchitecture: amd64`nDepends: libx11-6, libice6, libsm6, libfontconfig1`nMaintainer: VFW Post 2480`nDescription: Local VFW post manager`n Desktop application for membership records, dues, reports, inventory, and import/export.`n"
    [System.IO.File]::WriteAllText((Join-Path $debian "control"), $control)

    $wslDeb = (wsl -d Ubuntu-24.04 -- wslpath -a ($debPath -replace '\\', '/')).Trim()
    wsl -d Ubuntu-24.04 -- bash -lc "rm -rf /tmp/vfw-deb && mkdir -p /tmp/vfw-deb && cp -a '$((wsl -d Ubuntu-24.04 -- wslpath -a ($stage -replace '\\', '/')).Trim())/.' /tmp/vfw-deb/ && find /tmp/vfw-deb -type d -exec chmod 755 {} + && find /tmp/vfw-deb -type f -exec chmod 644 {} + && chmod 755 /tmp/vfw-deb/DEBIAN /tmp/vfw-deb/opt/vfw-post-manager/PostManager /tmp/vfw-deb/usr/bin/vfw-post-manager && find /tmp/vfw-deb/opt/vfw-post-manager -type f -name '*.so' -exec chmod 755 {} + && dpkg-deb --build /tmp/vfw-deb '$wslDeb'"
    if ($LASTEXITCODE -ne 0) {
        throw "Could not build the Debian package."
    }
}

New-Item -ItemType Directory -Path $publishRoot -Force | Out-Null

$winOut = Join-Path $publishRoot "win-x64"
$linuxOut = Join-Path $publishRoot "linux-x64"
$macArmOut = Join-Path $publishRoot "osx-arm64"
$macIntelOut = Join-Path $publishRoot "osx-x64"

Publish-Project $windowsProject "win-x64" $winOut $true
Copy-Item (Join-Path $winOut "PostManager.exe") (Join-Path $publishRoot "PostManager.exe") -Force
$inno = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $inno) {
    throw "Inno Setup 6 is required to build VFW-Post-Manager-Setup.exe."
}
& $inno (Join-Path $PSScriptRoot "PostManager.iss")
if ($LASTEXITCODE -ne 0) {
    throw "The Windows installer build failed."
}

Publish-Project $desktopProject "linux-x64" $linuxOut $false
New-DebPackage $linuxOut (Join-Path $publishRoot "vfw-post-manager_${version}_amd64.deb")

Publish-Project $desktopProject "osx-arm64" $macArmOut $false
New-MacApp $macArmOut (Join-Path $publishRoot "VFW Post Manager-osx-arm64.app")
wsl -d Ubuntu-24.04 -- bash -lc "chmod +x '$((wsl -d Ubuntu-24.04 -- wslpath -a ((Join-Path $publishRoot 'VFW Post Manager-osx-arm64.app\Contents\MacOS\PostManager') -replace '\\','/')).Trim())' && find '$((wsl -d Ubuntu-24.04 -- wslpath -a ((Join-Path $publishRoot 'VFW Post Manager-osx-arm64.app\Contents\MacOS') -replace '\\','/')).Trim())' -type f \\( -name '*.dylib' -o -name '*.so' \\) -exec chmod +x {} +"

Publish-Project $desktopProject "osx-x64" $macIntelOut $false
New-MacApp $macIntelOut (Join-Path $publishRoot "VFW Post Manager-osx-x64.app")
wsl -d Ubuntu-24.04 -- bash -lc "chmod +x '$((wsl -d Ubuntu-24.04 -- wslpath -a ((Join-Path $publishRoot 'VFW Post Manager-osx-x64.app\Contents\MacOS\PostManager') -replace '\\','/')).Trim())' && find '$((wsl -d Ubuntu-24.04 -- wslpath -a ((Join-Path $publishRoot 'VFW Post Manager-osx-x64.app\Contents\MacOS') -replace '\\','/')).Trim())' -type f \\( -name '*.dylib' -o -name '*.so' \\) -exec chmod +x {} +"

$publishUnix = (wsl -d Ubuntu-24.04 -- wslpath -a ($publishRoot -replace '\\', '/')).Trim()
wsl -d Ubuntu-24.04 -- bash -lc "cd '$publishUnix' && rm -f VFW-Post-Manager-osx-arm64.zip VFW-Post-Manager-osx-x64.zip && zip -qr VFW-Post-Manager-osx-arm64.zip 'VFW Post Manager-osx-arm64.app' && zip -qr VFW-Post-Manager-osx-x64.zip 'VFW Post Manager-osx-x64.app'"
if ($LASTEXITCODE -ne 0) {
    throw "Could not build the Mac zip packages."
}
python (Join-Path $PSScriptRoot "make-mac-dmg.py") (Join-Path $publishRoot "VFW Post Manager-osx-arm64.app") (Join-Path $publishRoot "VFW-Post-Manager-osx-arm64.dmg")
if ($LASTEXITCODE -ne 0) {
    throw "Could not build the Apple Silicon Mac disk image."
}
python (Join-Path $PSScriptRoot "make-mac-dmg.py") (Join-Path $publishRoot "VFW Post Manager-osx-x64.app") (Join-Path $publishRoot "VFW-Post-Manager-osx-x64.dmg")
if ($LASTEXITCODE -ne 0) {
    throw "Could not build the Intel Mac disk image."
}

Write-Host "Published Windows, Linux, and Mac builds to $publishRoot"
