# Gives a script a folder of its own for what it writes only for the moment: local\temp\<process>-<its start> in the clone or worktree that this
# file lies in. Git ignores it. TEMP and TMP lead there from then on, for the script and for all that it starts: compilers, tests, Python.
#
#   $ownTemp = & "$PSScriptRoot\own-temp.ps1"         first thing in a script that somebody starts by hand and that writes something for the moment
#   try { ... }
#   finally { & "$PSScriptRoot\own-temp.ps1" -Back $ownTemp }          the folder is gone, and everything is as before
#   & "$PSScriptRoot\own-temp.ps1" -Outside { ... }   starts something that stays open after us, with what was there before: Steam, and the games from it
#
# A script that is started by another one gets nothing here and uses the folder of the first. Two that run side by side have one each.
# What a stopped script left goes away at the next start, once its process is gone. Nothing else in local\temp is ever touched.
# tools\check.ps1 finds a script that writes for the moment without this.
param([string]$Back, [scriptblock]$Outside)
$ErrorActionPreference = 'Stop'
$names = 'TEMP', 'TMP', 'GIT_CEILING_DIRECTORIES'
# MTB_TEMP has our folder, and what the three were before. No path has a | in it.
$has = "$env:MTB_TEMP" -split '\|'
$exit = $global:LASTEXITCODE   # whoever calls this goes by the exit code of something else
function Set-Before { for ($i = 0; $i -lt 3; $i++) { [Environment]::SetEnvironmentVariable($names[$i], $has[$i + 1]) }; $env:MTB_TEMP = '' }
# With \\?\ a path may be longer than 260 characters, whatever is set on this PC. rd doesn't follow a link out of the folder.
function Remove-Folder([string]$folder) {
    for ($i = 0; $i -lt 10 -and [IO.Directory]::Exists($folder); $i++) { if ($i) { Start-Sleep -Milliseconds 200 }; cmd /c "rd /s /q `"$(if ($folder -notlike '\\*') { '\\?\' })$folder`" >nul 2>&1" }
}

try {
    if ($Outside) {
        $now = $env:MTB_TEMP, $env:TEMP, $env:TMP, $env:GIT_CEILING_DIRECTORIES
        if ($now[0]) { Set-Before }
        try { & $Outside } finally { $env:MTB_TEMP, $env:TEMP, $env:TMP, $env:GIT_CEILING_DIRECTORIES = $now }
        return
    }
    if ($PSBoundParameters.ContainsKey('Back')) {
        if (-not $Back) { return }   # it was another script's
        if ($has[0] -eq $Back) { Set-Before }
        Remove-Folder $Back
        if ([IO.Directory]::Exists($Back)) { Write-Warning "$Back is still in use, so it stays for now. The next start clears it" }
        return
    }
    if ($has[0] -and $has[0] -eq $env:TEMP -and [IO.Directory]::Exists($has[0])) { return }

    $all = "$(Split-Path $PSScriptRoot -Parent)\local\temp"
    # Windows gives the number of a process out again, so its start belongs to the name. A process that we may not look at counts as there.
    function Get-Stamp($process) { try { "$($process.Id)-$($process.StartTime.ToUniversalTime().ToString('ddHHmmss'))" } catch { '' } }
    [void][IO.Directory]::CreateDirectory($all)
    foreach ($old in Get-ChildItem -LiteralPath $all -Directory | Where-Object { $_.Name -match '^\d{1,9}-\d{8}$' }) {
        $process = Get-Process -Id ($old.Name -split '-')[0] -ErrorAction SilentlyContinue
        if (-not $process -or (Get-Stamp $process) -notin $old.Name, '') { Remove-Folder $old.FullName }
    }
    $own = "$all\$(Get-Stamp (Get-Process -Id $PID))"
    Remove-Folder $own   # the same window ran something before, and it couldn't be cleared then
    [void][IO.Directory]::CreateDirectory($own)
    $env:MTB_TEMP = $own, $env:TEMP, $env:TMP, $env:GIT_CEILING_DIRECTORIES -join '|'
    $env:TEMP = $env:TMP = $own
    # A folder in there that isn't a repository must not be taken for a part of ours.
    $env:GIT_CEILING_DIRECTORIES = @(($all -replace '\\', '/'); $env:GIT_CEILING_DIRECTORIES | Where-Object { $_ }) -join ';'
    $own
}
finally { $global:LASTEXITCODE = $exit }
