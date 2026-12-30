# Makes the zip for friends: dist\MandatoryTeamBuilding-<version>-<build>-for-friends.zip, with the DLL, README.md and
# every file in tools\release. Only from main as it stands on GitHub, whatever this clone believes of it: "Only main gets built for play tests" (the owner,
# 2026-12-27). Runs ..\tools\check.ps1 first, so what goes out is committed, built without warnings and tested.
#
#   tools\release.ps1
#
# In the texts, {version} and {build} are filled in. Their first line says which version they were written for: read
# them again for every version ("new since", what to try) and change that line, or this stops.
# A build only plays with one that has the same number, so everyone needs this one zip.
param([string]$Game, [string]$SlotTool)   # -SlotTool: as for build.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$version = [regex]::Match([IO.File]::ReadAllText("$root\src\Plugin.cs"), 'const string Version = "([^"]+)"').Groups[1].Value
if (-not $version) { throw 'No version in src\Plugin.cs' }
$commit = git -C $root rev-parse HEAD
$env:GIT_TERMINAL_PROMPT = '0'   # or git would wait here for a name and a password
$main = "$(git -C $root ls-remote origin refs/heads/main)" -replace '\s.*'
if ($LASTEXITCODE -or $main -notmatch '^[0-9a-f]{40}$') { throw "GitHub didn't say which commit main is, so there is no release" }
if ($commit -ne $main) { throw "This is $($commit.Substring(0, 7)), and main on GitHub is $($main.Substring(0, 7)). What people play is only made from main: merge and push first, then make the zip from that commit" }
$texts = [ordered]@{}
foreach ($name in (Get-ChildItem -LiteralPath "$PSScriptRoot\release" -File).Name) {
    $first, $rest = [IO.File]::ReadAllText("$PSScriptRoot\release\$name") -split '\r?\n', 2
    if ($first -cne "{written for $version}") { throw "tools\release\$name is for another version: '$first'. Read it again for $version, then change its first line to {written for $version}" }
    $texts[$name] = $rest
}

$options = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "$root\..\tools\check.ps1")
if ($Game) { $options += '-Game', $Game }
if ($SlotTool) { $options += '-SlotTool', $SlotTool }
powershell $options | Out-Host
if ($LASTEXITCODE) { throw 'The check failed, so there is no release' }

$dll = "$root\ShipCoop.dll"
$build = powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\build-id.ps1" $dll
if ($LASTEXITCODE) { throw "Can't read the build number of $dll" }
$texts['README.md'] = [IO.File]::ReadAllText("$root\README.md")
$zipFile = "$root\dist\MandatoryTeamBuilding-$version-$build-for-friends.zip"
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
if (Test-Path -LiteralPath $zipFile) { Remove-Item -LiteralPath $zipFile }   # the same build again

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::Open($zipFile, 'Create')
try {
    foreach ($name in $texts.Keys) {
        $text = $texts[$name].Replace('{version}', $version).Replace('{build}', $build) -replace '\r?\n', "`r`n"
        $writer = New-Object IO.StreamWriter($zip.CreateEntry($name).Open(), (New-Object Text.UTF8Encoding($false)))
        try { $writer.Write($text) } finally { $writer.Dispose() }
    }
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $dll, 'BepInEx/plugins/ShipCoop.dll')
}
finally { $zip.Dispose() }

# Read back what friends will get.
$zip = [IO.Compression.ZipFile]::OpenRead($zipFile)
try {
    $stream = $zip.GetEntry('BepInEx/plugins/ShipCoop.dll').Open()
    try { $inside = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash } finally { $stream.Dispose() }
    if ($inside -ne (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash) { throw "The DLL in $zipFile is not the one that was built" }
}
finally { $zip.Dispose() }
$commit = $commit.Substring(0, 7)
"Made $zipFile"
"Version $version, build $build, from commit $commit, which is main on $("$(git -C $root remote get-url origin)" -replace '//.*@', '//')"
"To find the source of this build again later: git tag v$version-$build $commit"
