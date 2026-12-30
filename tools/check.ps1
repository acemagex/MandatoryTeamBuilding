# The one check that must pass before a merge.
#
#   tools\check.ps1          everything: the quick checks, then coop\build.ps1 (warnings are errors, all offline tests). Needs the game
#   tools\check.ps1 -Report  and tells GitHub the result for this commit, as "Builds with the game". Push it first
#   tools\check.ps1 -Quick   only the quick ones, on what is staged. The pre-commit hook runs this
#
# Quick checks: no marks of a clash that a merge left behind, the version and protocol number agree everywhere, no two runs in the game have the same number, no game
# files or binaries of unknown origin, no personal paths, links between docs work, no script that writes into the system's temp folder, no likely secrets (tools\secret-scan.ps1; -Quick looks for those only in the
# files that are staged).
# Every problem is listed before it stops, and the exit code is 0 only when there are none.
# coop\tools\test-tools.ps1 proves that each check fails when it should.
# -SlotTool: as for coop\build.ps1. With none, whoever calls this has the turn already.
param([switch]$Quick, [switch]$Report, [string]$Game, [string]$SlotTool)
$ErrorActionPreference = 'Stop'
if ($Quick -and $Report) { throw '-Report is for the full check' }
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
try { [Console]::OutputEncoding = New-Object Text.UTF8Encoding($false) } catch { }   # git writes file names as UTF-8
$script:problems = 0
$ownTemp = & "$PSScriptRoot\own-temp.ps1"
try {

function Show-Result([string]$name, [object[]]$found) {
    $found = @($found | Where-Object { $_ })
    if ($found.Count -eq 0) { "ok    $name"; return }
    $script:problems += $found.Count
    "FAIL  $name"
    $found | ForEach-Object { "        $_" }
}

# What git has staged, or committed when nothing is, laid out as files. The checks read that and not the folder,
# where a file may be newer than what is being committed, or not be in git at all.
$snapshot = "$env:TEMP\check-$PID"
New-Item -ItemType Directory $snapshot | Out-Null
try {
    git checkout-index --all --force "--prefix=$($snapshot -replace '\\', '/')/"
    if ($LASTEXITCODE) { throw 'git could not list what is staged' }
    $files = @(git -c core.quotePath=false ls-files)
    if ($LASTEXITCODE -or $files.Count -eq 0) { throw 'git lists no files' }

    function Read-Snapshot([string]$file) {
        $path = Join-Path $snapshot $file
        if (Test-Path -LiteralPath $path) { [IO.File]::ReadAllText($path) } else { '' }
    }

    # ---- The version and the protocol number

    function Test-Versions {
        $code = ($files | Where-Object { $_ -like 'coop/src/*.cs' } | ForEach-Object { Read-Snapshot $_ }) -join "`n"
        $number = @{}
        foreach ($one in @(@('version', 'const string Version = "([^"]+)"'), @('protocol', 'const int Protocol = (\d+)'))) {
            $hits = [regex]::Matches($code, $one[1])
            if ($hits.Count -ne 1) { "src: expected one '$($one[1])', found $($hits.Count)"; return }
            $number[$one[0]] = $hits[0].Groups[1].Value
        }
        $csv = Read-Snapshot 'coop/reference/versions.csv'
        $messages = Read-Snapshot 'coop/docs/network-messages.md'
        # As they stand there: numbers are given out ahead of time, so a lower one can land after a higher one.
        $rows = @([regex]::Matches($messages, '(?m)^\| (\d+) \|') | ForEach-Object { [int]$_.Groups[1].Value })
        $history = $rows[-1]
        # Two branches that both go from 31 to 32 merge without a conflict in Protocol.cs, though they mean different things.
        $rows | Group-Object | Where-Object Count -gt 1 | ForEach-Object { "docs/network-messages.md: protocol $($_.Name) is in the history $($_.Count) times. Did two branches take the same number? Give one of them another" }
        foreach ($place in @(
            @('version', 'reference/versions.csv, row shipcoop', [regex]::Match($csv, '(?m)^"shipcoop","([^"]*)"').Groups[1].Value),
            @('protocol', 'reference/versions.csv, row shipcoop-protocol', [regex]::Match($csv, '(?m)^"shipcoop-protocol[^"]*","([^"]*)"').Groups[1].Value),
            @('version', 'docs/network-messages.md, title', [regex]::Match($messages, '^# [^\n]*\(([\d.]+), protocol \d+\)').Groups[1].Value),
            @('protocol', 'docs/network-messages.md, title', [regex]::Match($messages, '^# [^\n]*\([\d.]+, protocol (\d+)\)').Groups[1].Value),
            @('protocol', 'docs/network-messages.md, last row of the history', "$history"),
            @('version', 'README.md, title', [regex]::Match((Read-Snapshot 'coop/README.md'), '^\uFEFF?# [^\n]* ([\d.]+)\s*(\n|$)').Groups[1].Value))) {
            if ($place[2] -cne $number[$place[0]]) { "$($place[1]): $($place[0]) '$($place[2])', but src says '$($number[$place[0]])'" }
        }
    }

    # Two branches can both take the next number for a run in the game. They may merge without a conflict, and then one of the two is never played.
    function Test-Runs {
        [regex]::Matches((Read-Snapshot 'coop/test/game-run.ps1'), '\bRun = (\d+);') | Group-Object { $_.Groups[1].Value } | Where-Object Count -gt 1 |
            ForEach-Object { "test/game-run.ps1: run $($_.Name) is there $($_.Count) times. Did two branches take the same number? Give one of them another" }
    }

    # ---- Game files, and anything of unknown origin

    $never = '\.(dll|exe|pdb|mdb|assets|resource|ress|bundle|bank|bnk|wem|pck|unity3d|level|lpw)$'
    $neverIn = '^((coop|builder)/)?(local|reference/game-index|test/obj|dist)/'
    $asset = '\.(png|jpe?g|gif|tga|dds|psd|exr|hdr|bmp|webp|wav|ogg|mp3|flac|aiff?|fbx|obj|blend|casc|glb|gltf|dae|anim|controller|prefab|mat|asset|mesh|shader|ttf|otf|zip|7z|rar)$'
    function Test-Origins {
        $known = @{}
        # Each mod has a list of its own, and names its files as they are called in its folder.
        foreach ($mod in 'coop', 'builder' | Where-Object { $files -ccontains "$_/reference/assets.csv" }) {
            foreach ($row in ConvertFrom-Csv (Read-Snapshot "$mod/reference/assets.csv")) {
                if (-not $row.made_by -or -not $row.may_be_used_because) { "$mod/reference/assets.csv: $($row.file) doesn't say who made it, or why we may use it" }
                if ($files -cnotcontains "$mod/$($row.file)") { "$mod/reference/assets.csv: $($row.file) isn't in git" }
                $known["$mod/$($row.file)"] = $true
            }
        }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        foreach ($f in $files) {
            if ($f -match $neverIn) { "${f}: this folder is never committed"; continue }
            if ($f -match $never) { "${f}: a built or game file, never committed"; continue }
            $path = Join-Path $snapshot $f
            $bytes = New-Object byte[] 8000
            $stream = [IO.File]::OpenRead($path)
            try { $n = $stream.Read($bytes, 0, $bytes.Length) } finally { $stream.Dispose() }
            $start = [Text.Encoding]::ASCII.GetString($bytes, 0, [Math]::Min($n, 8))
            if ($start -cmatch '^(UnityFS|UnityWeb|UnityRaw|MZ|BKHD|AKPK)') { "${f}: a built or game file under another name, never committed"; continue }
            $binary = [Array]::IndexOf($bytes, [byte]0, 0, $n) -ge 0
            if (($binary -or $f -match $asset) -and -not $known[$f]) { "${f}: a binary or asset of unknown origin. Add it to its mod's reference/assets.csv, or remove it" }
            if ($f -match '\.zip$') {
                $zip = [IO.Compression.ZipFile]::OpenRead($path)
                try { $zip.Entries | Where-Object { $_.FullName -match "$never|$asset" -and $_.Name -cne 'ShipCoop.dll' } | ForEach-Object { "${f}: has $($_.FullName) in it" } } finally { $zip.Dispose() }
            }
        }
    }

    # ---- Personal paths and addresses. Code may name $env:APPDATA, $HOME or <user> instead

    $users = '(?i)(?:\b[a-z]:|/[a-z])[\\/]+Users[\\/]+(?!Public\b|Default\b|Jane\b|[<%${*\[])[^\\/\s"''`<>|]+'   # Jane is the made-up player in test\ReportTests.cs
    $mail = '(?i)\b[a-z0-9._%+-]+@(?!example\.|users\.noreply\.github\.com|noreply\.)(?:[a-z0-9-]+\.)+[a-z]{2,}\b(?<!noreply@anthropic\.com)'
    $home_ = Split-Path (Resolve-Path (git rev-parse --git-common-dir)).Path -Parent   # where this PC keeps the project
    $here = ($home_ -split '[\\/]+' | ForEach-Object { [regex]::Escape($_) }) -join '[\\/]+'
    function Find-Personal([string]$name, [string]$text) {
        foreach ($rule in @(@($users, "a user's folder"), @($mail, 'an e-mail address'), @("(?i)$here\b", "this PC's project folder"))) {
            foreach ($hit in [regex]::Matches($text, $rule[0])) { "${name}:$(($text.Substring(0, $hit.Index) -split "`n").Count): $($rule[1]), $($hit.Value)" }
        }
    }
    function Test-Personal {
        foreach ($f in $files) {
            if ($f -match '\.zip$') {
                $zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $snapshot $f))
                try {
                    foreach ($entry in $zip.Entries) {
                        $reader = New-Object IO.StreamReader($entry.Open(), [Text.Encoding]::GetEncoding(28591))
                        try { Find-Personal "$f, $($entry.FullName)" ($reader.ReadToEnd() -replace "`0", '') } finally { $reader.Dispose() }   # without zeros, a program's texts read as text too
                    }
                } finally { $zip.Dispose() }
            }
            else { Find-Personal $f (Read-Snapshot $f) }
        }
    }

    # ---- Links between docs

    function Get-Anchors([string]$text) {
        $seen = @{}
        foreach ($h in [regex]::Matches(($text -replace '(?ms)^(```|~~~).*?^\1', ''), '(?m)^#{1,6}\s+(.+?)\s*#*\s*$')) {
            $a = (($h.Groups[1].Value -replace '\[([^\]]*)\]\([^)]*\)', '$1').ToLowerInvariant() -replace '[^\p{L}\p{N}\s_-]', '') -replace '\s', '-'
            if ($seen.ContainsKey($a)) { $seen[$a]++; "$a-$($seen[$a])" } else { $seen[$a] = 0; $a }
        }
        [regex]::Matches($text, '<a (?:id|name)="([^"]+)"') | ForEach-Object { $_.Groups[1].Value }
    }
    function Test-Links {
        # GitHub tells upper and lower case apart, Windows doesn't, so names are compared with git's list.
        $there = New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
        foreach ($f in $files) { $p = $f; while ($p) { [void]$there.Add($p); $p = if ($p.Contains('/')) { $p.Substring(0, $p.LastIndexOf('/')) } else { '' } } }
        foreach ($f in $files | Where-Object { $_ -match '\.md$' }) {
            $text = [regex]::Replace((Read-Snapshot $f), '(?ms)^\s*(```|~~~).*?^\s*\1|`[^`\n]+`', { param($m) $m.Value -replace '[^\n]', ' ' })   # code isn't a link; lines stay where they are
            foreach ($link in [regex]::Matches($text, '\]\(\s*(?:<([^>\n]+)>|([^)\s]+))(?:\s+"[^"\n]*")?\s*\)|(?m)^\s*\[[^\]\n]+\]:\s+(?:<([^>\n]+)>|(\S+))')) {
                $to = ($link.Groups[1].Value, $link.Groups[2].Value, $link.Groups[3].Value, $link.Groups[4].Value) -ne '' | Select-Object -First 1
                if ($to -match '^[a-z][a-z0-9+.-]*:') { continue }   # other sites
                $line = ($text.Substring(0, $link.Index) -split "`n").Count
                $path, $anchor = $to -split '#', 2
                $target = $f
                if ($path) {
                    $parts = New-Object Collections.Generic.List[string]
                    if (-not $path.StartsWith('/') -and $f.Contains('/')) { $f.Substring(0, $f.LastIndexOf('/')) -split '/' | ForEach-Object { $parts.Add($_) } }
                    $out = $false
                    foreach ($p in [Uri]::UnescapeDataString($path) -split '/') {
                        if ($p -eq '' -or $p -eq '.') { continue }
                        if ($p -eq '..') { if ($parts.Count) { $parts.RemoveAt($parts.Count - 1) } else { $out = $true } } else { $parts.Add($p) }
                    }
                    $target = $parts -join '/'
                    if ($out -or ($target -and -not $there.Contains($target))) { "${f}:${line}: $to doesn't exist in git"; continue }
                }
                if ($anchor -and $target -match '\.md$' -and @(Get-Anchors (Read-Snapshot $target)) -cnotcontains $anchor.ToLowerInvariant()) { "${f}:${line}: $target has no heading #$anchor" }
            }
        }
    }

    if (-not $Quick) {
        # Uncommitted work is in the build but not in the merge, so the answer would be about something else.
        Show-Result 'everything is committed' @(git status --porcelain)
    }
    # ---- What scripts write only for the moment

    # Theirs is a folder in local\temp of their own clone, where everybody sees what a stopped one left, and the next one clears it.
    function Test-Temporary {
        foreach ($f in $files | Where-Object { $_ -like '*.ps1' }) {
            $text = Read-Snapshot $f; $hit = [regex]::Match($text, 'GetTemp(?:Path|FileName)|New-TemporaryFile|\$env:TE?MP\b|\bdotnet build\b')
            if ($hit.Success -and $text -notmatch 'own-temp\.ps1') { "${f}: with '$($hit.Value)' it writes into the system's temp folder. Let it call tools\own-temp.ps1 first, whose top says how" }
        }
    }

    Show-Result 'merges finished' @(git -c core.quotePath=false grep --cached -nIE '^(<<<<<<<|>>>>>>>)( |$)'); Show-Result 'version and protocol number' @(Test-Versions); Show-Result 'numbers of the runs in the game' @(Test-Runs)
    Show-Result 'game files and origins' @(Test-Origins)
    Show-Result 'personal paths' @(Test-Personal)
    Show-Result 'links between docs' @(Test-Links)
    Show-Result 'temporary files' @(Test-Temporary)
    $said = @(& "$PSScriptRoot\secret-scan.ps1" -Staged:$Quick -Ignore "$root\.secret-scan-ignore")
    Show-Result 'secrets' $(if ($LASTEXITCODE) { $said } else { @() })
}
finally { Remove-Item -LiteralPath $snapshot -Recurse -Force }

if (-not $Quick) {
    # The path counts from the worktree, or is a full one: the app sets that for its worktrees. Either way it has to lead to a hook like ours.
    $hook = [IO.Path]::Combine($root, "$(git config core.hooksPath)", 'pre-commit')
    if (-not (Test-Path -LiteralPath $hook) -or [IO.File]::ReadAllText($hook) -notmatch 'tools/check\.ps1') { 'note  the pre-commit hook is off in this clone. Turn it on with: tools\setup.ps1' }
    $options = @{}
    if ($Game) { $options.Game = $Game }
    if ($SlotTool) { $options.SlotTool = $SlotTool }
    try { & "$root\coop\build.ps1" @options; Show-Result 'build and offline tests' @() }
    catch { Show-Result 'build and offline tests' @("$_") }
}
if ($Report) {
    # On this commit and no other: a new one needs a new check. Only who may write to the repository can say it.
    $state = if ($script:problems) { 'failure' } else { 'success' }
    $commit = git rev-parse HEAD
    gh api "repos/{owner}/{repo}/statuses/$commit" -f "state=$state" -f 'context=Builds with the game' -f 'description=tools\check.ps1, on a PC with the game' --silent
    if ($LASTEXITCODE) { $script:problems++; 'FAIL  told GitHub. Is this commit pushed, are you signed in (gh auth status), and may you write to this repository? If not, leave -Report out' } else { "ok    told GitHub: $state for $($commit.Substring(0, 7))" }
}
if ($script:problems) { "$($script:problems) problem$(if ($script:problems -ne 1) { 's' }) found"; exit 1 }
if ($Quick) { 'Quick checks passed' } else { "All checks passed for $(git rev-parse --short HEAD)" }
exit 0
}
finally { & "$PSScriptRoot\own-temp.ps1" -Back $ownTemp }
