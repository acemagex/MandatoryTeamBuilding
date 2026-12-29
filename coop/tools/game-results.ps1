# What the runs in the game had to say: every line with a verdict, of the newest time that each run was made.
#
#   tools\game-results.ps1                                  the runs in local\game-run
#   tools\game-results.ps1 -Folder <a>, <b>                 those of other folders, such as one piece of them
#   tools\game-results.ps1 -Against <folder>                only what is different from the runs in there, and which runs are missing
#   tools\game-results.ps1 -Against <folder> -As 59=12,60=14  the same, for runs that do what others did: 59 is compared with 12
#   tools\game-results.ps1 -Patches                         what Harmony patched, from the game's log. Also with -Against
#
# A run can end with DONE and still have a FAIL in it. What each run has to show: docs\game-tests.md.
# Exit code: with -Against 1 when something is different, otherwise 0. 2: there are no runs.
param([string[]]$Folder = @("$(Split-Path $PSScriptRoot -Parent)\local\game-run"), [string]$Against, [string[]]$As = @(), [switch]$Patches)
$ErrorActionPreference = 'Stop'

function Get-Runs([string[]]$from) {
    $found = @{}
    foreach ($f in Get-ChildItem $from -Recurse -File -Filter 'run-*.txt' -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^run-\d+\.txt$' } | Sort-Object LastWriteTime) { $found[[int]($f.BaseName -replace 'run-')] = $f }
    if (-not $found.Count) { Write-Host "No runs in $($from -join ', ')"; exit 2 }
    $found
}
# The text of a line without its times and numbers, so that the same line of another run is found.
function Get-Verdicts([IO.FileInfo]$file) {
    $text = [IO.File]::ReadAllText($file.FullName)
    [pscustomobject]@{ What = 'Result'; Verdict = [regex]::Match($text, 'Result: (\w+)').Groups[1].Value; Line = [regex]::Match($text, 'Result: [^\r\n]*').Value }
    [pscustomobject]@{ What = 'own saves unchanged'; Verdict = [regex]::Match($text, 'saves are unchanged: (\w+)').Groups[1].Value; Line = '' }
    foreach ($line in $text -split '\r?\n') {
        if ($line -cnotmatch '\b(RESULT|PASS|PASSED|passed|FAIL|FAILED|SKIP|NOTHING|COMPARE|TOTAL|Exception)\b|Exception:|^\[(Error|Fatal) ') { continue }
        $line = $line -replace '^\[\w+ *: *[^\]]*\] ?', '' -replace '^\[coop\] ', '' -replace '^\d+(\.\d+)?s |^\d\d:\d\d:\d\d ', ''
        $verdict = if ($line -cmatch '\b(FAILED|FAIL|SKIP|NOTHING)\b') { $Matches[1] } elseif ($line -cmatch '\b(PASS|PASSED|passed|OK)\b') { 'PASS' } elseif ($line -cmatch '^TOTAL (\d+ of \d+)') { $Matches[1] }
            elseif ($line -cmatch '^COMPARE .* 0 only there, 0 only here\. Groups: (\d+) there, \1 here, \1 the same') { 'the same ship' } elseif ($line -cmatch '^COMPARE') { 'NOT the same ship' } else { 'see the line' }
        $what = ($line -replace '[-+]?\d[\d.,]*', '#') -replace '\b(True|False)\b', '?' -creplace '[:,(].*', ''
        [pscustomobject]@{ What = $what; Verdict = $verdict; Line = $line }
    }
}
function Get-Patches([IO.FileInfo]$file) {
    $log = Join-Path $file.DirectoryName "$($file.BaseName)\Player.log"
    if (Test-Path -LiteralPath $log) { [IO.File]::ReadAllLines($log) | Where-Object { $_ -match '\]\s*Patching .+ with \d+ prefixes' } | ForEach-Object { [regex]::Match($_, 'Patching (.+)').Groups[1].Value.Trim() } | Sort-Object }
}
# Which builds made these runs, and with which tests, from the game's log. More than one can't be compared as if it were one.
function Get-Builds($runs) {
    $of = @{}
    foreach ($n in $runs.Keys | Sort-Object) {
        $log = Join-Path $runs[$n].DirectoryName "run-$n\Player.log"
        $text = if (Test-Path -LiteralPath $log) { [IO.File]::ReadAllText($log) } else { '' }
        $build = [regex]::Match($text, '\bbuild ([0-9a-f]{8})\b').Groups[1].Value; $tests = [regex]::Match($text, '\bShipCoop\.Tests\.dll ([0-9a-f]{8})\b').Groups[1].Value
        $of["$(if ($build) { $build } else { 'unknown' })$(if ($tests) { " with tests $tests" })"] += @($n)   # a run without a plan has none, and one from before they had a DLL of their own
    }
    if ($of.Count -eq 1) { "build $($of.Keys)" } else { ($of.Keys | Sort-Object | ForEach-Object { "build $_ (run $($of[$_] -join ', '))" }) -join ' and ' }
}
# What a run was given on purpose (-Values), as its log says it. Nothing: the usual ones.
function Get-Values([IO.FileInfo]$file) { [regex]::Match([IO.File]::ReadAllText($file.FullName), 'Values on purpose: ([^\r\n]*?)\. RESULT').Groups[1].Value }
function Join-Counts([object[]]$verdicts) { ($verdicts | Group-Object Verdict | Sort-Object Name | ForEach-Object { "$($_.Count) $($_.Name)" }) -join ', ' }

$now = Get-Runs $Folder
if (-not $Against) {
    "made by $(Get-Builds $now)"
    foreach ($n in $now.Keys | Sort-Object) {
        if ($Patches) { "run ${n}:"; Get-Patches $now[$n] | ForEach-Object { "  $_" }; continue }
        $all = @(Get-Verdicts $now[$n])
        "run $n  ($($now[$n].Directory.Name))  $($all[0].Verdict), own saves unchanged: $($all[1].Verdict)$(if ([IO.File]::ReadAllText($now[$n].FullName) -match '(?m)^How the game itself ended: ([^\r\n]+)') { ", the game itself ended $($Matches[1])" })$(if ($own = Get-Values $now[$n]) { ", with values of its own: $own" })"
        $all | Select-Object -Skip 2 | ForEach-Object { "    $($_.Line)" }
    }
    exit 0
}
$then = Get-Runs $Against; $different = 0; $like = @{}
"now: $(Get-Builds $now)"; "then: $(Get-Builds $then)"
$As | ForEach-Object { $_ -split ',' } | Where-Object { $_ } | ForEach-Object { $a, $b = $_ -split '='; $like[[int]$a] = [int]$b }   # with powershell -File, a list arrives as one text
if ($like.Count) { $all = $now; $now = @{}; foreach ($n in $like.Keys) { if ($all[$n]) { $now[$n] = $all[$n]; $then[$n] = $then[$like[$n]] } else { "run ${n}: not made this time"; $different++ } } }
foreach ($n in $now.Keys | Sort-Object) {
    if (-not $then[$n]) { "run ${n}: $(if ($like[$n]) { "run $($like[$n]) is " })not in $Against"; $different++; continue }
    $a = if ($Patches) { @(Get-Patches $then[$n]) } else { @(Get-Verdicts $then[$n]) }
    $b = if ($Patches) { @(Get-Patches $now[$n]) } else { @(Get-Verdicts $now[$n]) }
    $odd = if ($Patches) {
        if (-not $a -or -not $b) { "nothing in the log of $(if ($a) { 'this run' } else { 'the run before' })" }
        else { Compare-Object $a $b | ForEach-Object { "$(if ($_.SideIndicator -eq '<=') { 'gone' } else { 'new ' })  $($_.InputObject)" } }
    } else {
        foreach ($what in @($a.What) + @($b.What) | Sort-Object -Unique -CaseSensitive) {
            $was = Join-Counts ($a | Where-Object What -CEQ $what); $is = Join-Counts ($b | Where-Object What -CEQ $what)
            if ($was -cne $is) { "$what   was: $(if ($was) { $was } else { 'not there' })   now: $(if ($is) { $is } else { 'not there' })" }
        }
    }
    # Then no difference says whether something got better or worse.
    $was = Get-Values $then[$n]; $is = Get-Values $now[$n]
    if ($was -cne $is) { $odd = @("NOT THE SAME VALUES, so the rest isn't better or worse   was: $(if ($was) { $was } else { 'all as usual' })   now: $(if ($is) { $is } else { 'all as usual' })") + @($odd | Where-Object { $_ }) }
    if ($odd) { "run ${n}:"; $odd | ForEach-Object { "  $_" }; $different += @($odd).Count } else { "run ${n}: the same$(if ($Patches) { ", $($b.Count) patches" })" }
}
$gone = @($then.Keys | Where-Object { -not $now[$_] } | Sort-Object)
if ($gone -and -not $like.Count) { "not made this time: run $($gone -join ', ')"; $different++ }
exit [int]($different -gt 0)
