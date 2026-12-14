<#
.SYNOPSIS
    Zips a multiplayer test build, uploads it to Google Drive and refreshes the shared Google Doc that lists all builds.

.DESCRIPTION
    1. Zips the build folder (newest one in Builds/Multiplayer_TestBuilds by default), leaving out *_DoNotShip folders.
    2. Uploads the zip to the "SummonSupport Builds" folder in Google Drive with rclone and makes an
       "anyone with the link can view" download link.
    3. Adds the build to shared_builds.json and regenerates the Google Doc "SummonSupport Test Builds"
       (same doc, same link every time), then prints the doc link and copies the new build's line to the clipboard.

    One-time setup (rclone + Google sign-in) is described in Docs/SharingBuilds.md.

.EXAMPLE
    .\ShareBuild.ps1                                   # share the newest build
    .\ShareBuild.ps1 -BuildFolder ..\..\Builds\Multiplayer_TestBuilds\2026-12-14_10-27 -Note "new map gen"
    .\ShareBuild.ps1 -ZipOnly                          # only make the zip
#>
param(
    [string]$BuildFolder,
    [string]$BuildsRoot = (Join-Path $PSScriptRoot '..\..\Builds\Multiplayer_TestBuilds'),
    [string]$Note = '',
    [string]$Remote = 'summonsupport-gdrive',
    [string]$DriveFolder = 'SummonSupport Builds',
    [string]$DocName = 'SummonSupport Test Builds',
    [switch]$ZipOnly
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$SharedDirName = '_Shared'

function Resolve-BuildFolder {
    if ($BuildFolder) { return (Resolve-Path $BuildFolder).Path }
    $newest = Get-ChildItem -Path $BuildsRoot -Directory |
        Where-Object { $_.Name -ne $SharedDirName -and (Get-ChildItem -Path $_.FullName -Filter '*.exe' -File) } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if (-not $newest) { throw "No build folder with an .exe found in $BuildsRoot" }
    return $newest.FullName
}

function New-BuildZip([string]$source, [string]$zipPath) {
    $rootName = [IO.Path]::GetFileNameWithoutExtension($zipPath)
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    $sourceFull = (Resolve-Path $source).Path.TrimEnd('\') + '\'
    $files = Get-ChildItem -Path $source -Recurse -File |
        Where-Object { $_.FullName.Substring($sourceFull.Length) -notmatch '(^|\\)[^\\]*_DoNotShip(\\|$)' }
    $zip = [IO.Compression.ZipFile]::Open($zipPath, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in $files) {
            $entryName = $rootName + '/' + $file.FullName.Substring($sourceFull.Length).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $entryName, [IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally { $zip.Dispose() }
}

function Find-Rclone {
    $cmd = Get-Command rclone -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $wingetExe = Get-ChildItem -Path (Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages') -Filter rclone.exe -Recurse -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($wingetExe) { return $wingetExe.FullName }
    return $null
}

function Invoke-Rclone {
    $output = & $script:Rclone @args 2>&1
    if ($LASTEXITCODE -ne 0) { throw "rclone $($args -join ' ') failed:`n$($output -join "`n")" }
    return $output
}

function Get-GitInfo {
    $branch = (& git -C $PSScriptRoot rev-parse --abbrev-ref HEAD 2>$null)
    $commit = (& git -C $PSScriptRoot rev-parse --short HEAD 2>$null)
    $dirty = (& git -C $PSScriptRoot status --porcelain --untracked-files=no 2>$null)
    if ($dirty) { $commit = "$commit (+ uncommitted changes)" }
    return @{ Branch = "$branch"; Commit = "$commit" }
}

function ConvertTo-HtmlText([string]$text) { return [Net.WebUtility]::HtmlEncode($text) }

function New-BuildsDocHtml($builds) {
    $rows = foreach ($b in $builds) {
        "<tr><td>$(ConvertTo-HtmlText $b.date)</td><td><a href=""$($b.link)"">Download $(ConvertTo-HtmlText $b.build)</a> ($($b.sizeMB) MB)</td>" +
        "<td>$(ConvertTo-HtmlText $b.branch)</td><td>$(ConvertTo-HtmlText $b.commit)</td><td>$(ConvertTo-HtmlText $b.note)</td></tr>"
    }
    $latest = $builds[0]
    return @"
<html><head><meta charset="utf-8"></head><body>
<h1>Summon Support - Test Builds</h1>
<p><b>Latest build:</b> <a href="$($latest.link)">$(ConvertTo-HtmlText $latest.build)</a> ($(ConvertTo-HtmlText $latest.date))</p>
<h2>How to play</h2>
<ol>
<li>Click a download link. Google Drive says it can't scan the file for viruses because it is large: click <b>Download anyway</b>.</li>
<li>Right-click the downloaded .zip, choose <b>Extract All</b>, and open the extracted folder.</li>
<li>Run <b>SummonSupport.exe</b>. If Windows shows "Windows protected your PC", click <b>More info</b>, then <b>Run anyway</b>.</li>
<li>Everyone in a session needs the same build. Use the newest one unless the host says otherwise.</li>
</ol>
<h2>All builds (newest first)</h2>
<table border="1" cellpadding="4">
<tr><th>Built</th><th>Download</th><th>Branch</th><th>Commit</th><th>Notes</th></tr>
$($rows -join "`n")
</table>
<p><i>This document is regenerated by Tools/BuildSharing/ShareBuild.ps1 each time a build is shared. Edits made here are overwritten.</i></p>
</body></html>
"@
}

# ---------------------------------------------------------------- package
$BuildsRoot = (Resolve-Path $BuildsRoot).Path
$source = Resolve-BuildFolder
$buildName = Split-Path $source -Leaf
$sharedDir = Join-Path $BuildsRoot $SharedDirName
New-Item -ItemType Directory -Force -Path $sharedDir | Out-Null
$zipName = "SummonSupport_$buildName.zip"
$zipPath = Join-Path $sharedDir $zipName

Write-Host "Zipping $source ..."
New-BuildZip $source $zipPath
$sizeMB = [math]::Round((Get-Item $zipPath).Length / 1MB)
Write-Host "Zip ready: $zipPath ($sizeMB MB)"
if ($ZipOnly) { return }

# ---------------------------------------------------------------- upload
$script:Rclone = Find-Rclone
if (-not $script:Rclone) {
    throw "rclone is not installed. Do the one-time setup in Docs/SharingBuilds.md, then run this again (the zip is already made)."
}
if (-not ((Invoke-Rclone listremotes) -contains "${Remote}:")) {
    throw "rclone has no '$Remote' remote yet. Do the one-time setup in Docs/SharingBuilds.md, then run this again."
}

$driveDir = "${Remote}:$DriveFolder"
Write-Host "Uploading $zipName to Google Drive ($DriveFolder) ..."
Invoke-Rclone copyto $zipPath "$driveDir/$zipName" --progress | Out-Null
$link = (Invoke-Rclone link "$driveDir/$zipName" | Select-Object -Last 1).ToString().Trim()
Write-Host "Download link: $link"

# ---------------------------------------------------------------- build list (local file, backed up next to the zips on Drive)
$manifestPath = Join-Path $sharedDir 'shared_builds.json'
if (-not (Test-Path $manifestPath)) {
    & $script:Rclone copyto "$driveDir/shared_builds.json" $manifestPath 2>$null
}
$builds = @()
if (Test-Path $manifestPath) { $builds = @(Get-Content $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json | ForEach-Object { $_ }) }

$git = Get-GitInfo
$entry = [pscustomobject]@{
    date   = (Get-Item $source).LastWriteTime.ToString('yyyy-MM-dd HH:mm')
    build  = $buildName
    branch = $git.Branch
    commit = $git.Commit
    sizeMB = $sizeMB
    link   = $link
    note   = $Note
}
$builds = @($entry) + @($builds | Where-Object { $_.build -ne $buildName })
ConvertTo-Json -InputObject $builds -Depth 3 | Set-Content -Path $manifestPath -Encoding UTF8
Invoke-Rclone copyto $manifestPath "$driveDir/shared_builds.json" | Out-Null

# ---------------------------------------------------------------- Google Doc
# Uploading as .html with --drive-import-formats html converts it into a Google Doc. With --drive-export-formats html
# rclone sees the existing doc under the same .html name and updates it in place, so the doc keeps its link.
$htmlPath = Join-Path $sharedDir "$DocName.html"
[IO.File]::WriteAllText($htmlPath, (New-BuildsDocHtml $builds), (New-Object Text.UTF8Encoding $false))
$docFlags = @('--drive-import-formats', 'html', '--drive-export-formats', 'html')
Write-Host "Updating Google Doc '$DocName' ..."
Invoke-Rclone copyto $htmlPath "$driveDir/$DocName.html" @docFlags | Out-Null
$docLink = (Invoke-Rclone link "$driveDir/$DocName.html" @docFlags | Select-Object -Last 1).ToString().Trim()

$line = "$($entry.date) | $buildName | $($entry.branch) @ $($entry.commit) | $link"
Set-Clipboard -Value $line
Write-Host ''
Write-Host "Shared $buildName" -ForegroundColor Green
Write-Host "Builds doc (send this to friends once, it always lists the newest build): $docLink" -ForegroundColor Green
Write-Host "Copied to clipboard: $line"
