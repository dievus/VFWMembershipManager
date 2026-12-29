$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$windowsProject = Join-Path $root "src\MembershipManager\MembershipManager.csproj"
$desktopProject = Join-Path $root "src\MembershipManager.Desktop\MembershipManager.Desktop.csproj"
$publishRoot = Join-Path $root "publish"
$version = "1.3.7"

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
    $plist = @"
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key>
  <string>VFW Membership Manager</string>
  <key>CFBundleDisplayName</key>
  <string>VFW Membership Manager</string>
  <key>CFBundleIdentifier</key>
  <string>org.vfw.post2480.membership</string>
  <key>CFBundleVersion</key>
  <string>$version</string>
  <key>CFBundleShortVersionString</key>
  <string>$version</string>
  <key>CFBundleExecutable</key>
  <string>MembershipManager</string>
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
    $opt = Join-Path $stage "opt\vfw-membership-manager"
    $bin = Join-Path $stage "usr\bin"
    $apps = Join-Path $stage "usr\share\applications"
    $debian = Join-Path $stage "DEBIAN"
    New-Item -ItemType Directory -Path $opt, $bin, $apps, $debian | Out-Null
    Copy-Item (Join-Path $linuxPublishDir "*") $opt -Recurse -Force
    $launcher = "#!/bin/sh`nexec /opt/vfw-membership-manager/MembershipManager `"`$@`"`n"
    [System.IO.File]::WriteAllText((Join-Path $bin "vfw-membership-manager"), $launcher)
    $desktop = "[Desktop Entry]`nName=VFW Membership Manager`nComment=Local VFW post membership records`nExec=/opt/vfw-membership-manager/MembershipManager`nTerminal=false`nType=Application`nCategories=Office;`n"
    [System.IO.File]::WriteAllText((Join-Path $apps "vfw-membership-manager.desktop"), $desktop)
    $control = "Package: vfw-membership-manager`nVersion: $version`nSection: utils`nPriority: optional`nArchitecture: amd64`nDepends: libx11-6, libice6, libsm6, libfontconfig1`nMaintainer: VFW Post 2480`nDescription: Local VFW post membership manager`n Desktop application for membership records, dues, reports, and import/export.`n"
    [System.IO.File]::WriteAllText((Join-Path $debian "control"), $control)

    $wslDeb = (wsl -d Ubuntu-24.04 -- wslpath -a ($debPath -replace '\\', '/')).Trim()
    wsl -d Ubuntu-24.04 -- bash -lc "rm -rf /tmp/vfw-deb && mkdir -p /tmp/vfw-deb && cp -a '$((wsl -d Ubuntu-24.04 -- wslpath -a ($stage -replace '\\', '/')).Trim())/.' /tmp/vfw-deb/ && find /tmp/vfw-deb -type d -exec chmod 755 {} + && find /tmp/vfw-deb -type f -exec chmod 644 {} + && chmod 755 /tmp/vfw-deb/DEBIAN /tmp/vfw-deb/opt/vfw-membership-manager/MembershipManager /tmp/vfw-deb/usr/bin/vfw-membership-manager && find /tmp/vfw-deb/opt/vfw-membership-manager -type f -name '*.so' -exec chmod 755 {} + && dpkg-deb --build /tmp/vfw-deb '$wslDeb'"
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
Copy-Item (Join-Path $winOut "MembershipManager.exe") (Join-Path $publishRoot "MembershipManager.exe") -Force

Publish-Project $desktopProject "linux-x64" $linuxOut $false
New-DebPackage $linuxOut (Join-Path $publishRoot "vfw-membership-manager_${version}_amd64.deb")

Publish-Project $desktopProject "osx-arm64" $macArmOut $false
New-MacApp $macArmOut (Join-Path $publishRoot "VFW Membership Manager-osx-arm64.app")
wsl -d Ubuntu-24.04 -- bash -lc "chmod +x '$((wsl -d Ubuntu-24.04 -- wslpath -a ((Join-Path $publishRoot 'VFW Membership Manager-osx-arm64.app\Contents\MacOS\MembershipManager') -replace '\\','/')).Trim())' && find '$((wsl -d Ubuntu-24.04 -- wslpath -a ((Join-Path $publishRoot 'VFW Membership Manager-osx-arm64.app\Contents\MacOS') -replace '\\','/')).Trim())' -type f \\( -name '*.dylib' -o -name '*.so' \\) -exec chmod +x {} +"

Publish-Project $desktopProject "osx-x64" $macIntelOut $false
New-MacApp $macIntelOut (Join-Path $publishRoot "VFW Membership Manager-osx-x64.app")
wsl -d Ubuntu-24.04 -- bash -lc "chmod +x '$((wsl -d Ubuntu-24.04 -- wslpath -a ((Join-Path $publishRoot 'VFW Membership Manager-osx-x64.app\Contents\MacOS\MembershipManager') -replace '\\','/')).Trim())' && find '$((wsl -d Ubuntu-24.04 -- wslpath -a ((Join-Path $publishRoot 'VFW Membership Manager-osx-x64.app\Contents\MacOS') -replace '\\','/')).Trim())' -type f \\( -name '*.dylib' -o -name '*.so' \\) -exec chmod +x {} +"

Write-Host "Published Windows, Linux, and Mac builds to $publishRoot"
