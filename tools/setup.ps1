# Sets up a fresh clone, and says what is missing on this PC. Installs nothing by itself, and changes only this clone's own git settings.
#
#   tools\setup.ps1                          the hook, a look at what is there, and one build with all offline tests
#   tools\setup.ps1 -Game "<game folder>"    if the game isn't in Steam's usual folder
#   tools\setup.ps1 -NoBuild                 without the build
param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker', [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$script:missing = 0
function Show([bool]$there, [string]$name, [string]$how) { if ($there) { "ok       $name" } else { $script:missing++; "MISSING  $name. $how" } }
function Has([string]$program) { [bool](Get-Command $program -ErrorAction SilentlyContinue) }
# What a program says, without stopping here when it writes to its error output.
function Ask([scriptblock]$what) { $ErrorActionPreference = 'Continue'; try { @(& $what 2>$null) } catch { @() } }

if (-not (Has 'git')) { throw 'git is missing: https://git-scm.com/' }
# A copy in git's own folder, named by its full path. With a path into the clone, a branch of somebody else would bring hooks of its own, and git
# would run them at the checkout, before anybody has read them.
$own = git -C $root rev-parse --path-format=absolute --git-common-dir
if ($LASTEXITCODE -or -not $own) { throw "$root is no clone of the repository, so the commit hook could not be turned on" }
[void](New-Item -ItemType Directory -Force -Path "$own/hooks")
Copy-Item -LiteralPath "$root\.githooks\pre-commit" -Destination "$own/hooks/pre-commit" -Force
git -C $root config core.hooksPath "$own/hooks"
if ($LASTEXITCODE) { throw 'git refused the setting for the commit hook' }
'ok       the commit hook is on'

# coop\global.json says which SDK: the newest patch of that one.
$wants = [regex]::Match([IO.File]::ReadAllText("$root\coop\global.json"), '"version": "(\d+\.\d+\.\d)').Groups[1].Value
$sdk = (Has 'dotnet') -and (Ask { dotnet --list-sdks } | Where-Object { $_.StartsWith($wants) })
Show $sdk "Microsoft's .NET SDK $wants.." 'winget install Microsoft.DotNet.SDK.10'
$gh = Has 'gh'
Show $gh 'the GitHub command line' 'winget install GitHub.cli'
if ($gh) { [void](Ask { gh auth status }); Show ($LASTEXITCODE -eq 0) 'signed in to GitHub' 'Run: gh auth login' }

$hasGame = Test-Path -LiteralPath "$Game\Shipbreaker_Data\Managed"
Show $hasGame 'the game' "It isn't in $Game. Say where it is with -Game. Without it only the offline tests run here"
$hasBepInEx = Test-Path -LiteralPath "$Game\BepInEx\core\BepInEx.dll"
if ($hasGame) { Show $hasBepInEx 'BepInEx' 'Unpack BepInEx 5 for Windows x64 into the game folder, and start the game once: https://github.com/BepInEx/BepInEx/releases' }

if (-not $NoBuild -and $sdk) {
    ''
    if ($hasGame -and $hasBepInEx) { & "$root\coop\build.ps1" -Game $Game } else { 'Only the offline tests, as the build needs the game with BepInEx:'; & "$root\coop\build.ps1" -Test }
}
''
if ($script:missing) { "$($script:missing) thing$(if ($script:missing -ne 1) { 's' }) missing, see above. Then run this again." } else { 'All there. What waits for you: tools\waiting.ps1' }
exit [int][bool]$script:missing
