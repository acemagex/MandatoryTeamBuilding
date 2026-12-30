# The settings of the repository on GitHub, as they should be: labels, how pull requests are merged, and what protects main.
# Only its owner can change them. Can be run again at any time.
#
#   tools\github.ps1                     says what it would do
#   tools\github.ps1 -Apply              labels and settings
#   tools\github.ps1 -Apply -Protect     and the protection of main. Only after the first "Offline checks" there, and one "Builds with the game"
#
# One case without a review, by the owner alone: gh api -X DELETE repos/<owner>/<name>/branches/main/protection/enforce_admins
# and afterwards -Apply -Protect again.
param([string]$Repo = 'acemagex/MandatoryTeamBuilding', [switch]$Apply, [switch]$Protect)
$ErrorActionPreference = 'Stop'
$labels = @(
    @('type:bug', 'd73a4a', "Something doesn't work or looks wrong"),
    @('type:task', '1d76db', 'Something to build or change'),
    @('area:coop', 'bfdadc', 'The co-op mod'),
    @('area:builder', 'fef2c0', 'The ship builder, or both mods together'),
    @('area:tools', 'ededed', 'Builds, checks, tests and this repository'),
    @('area:docs', 'd4c5f9', 'Pages and rules'),
    @('area:animation', 'f7c6c7', 'Moves of the suit'),
    @('area:sound', 'c2e0c6', 'Sounds and voices'),
    @('agent-ready', '2cbe4e', 'Says all that a coding agent needs. Free to take'),
    @('good first issue', '7057ff', 'Small, to begin with'),
    @('needs-decision', 'fbca04', 'Waits for the owner: talk before writing code'),
    @('needs-game-run', 'e99695', 'Built. Somebody has to see it in the game'),
    @('blocked', 'b60205', 'Waits for another issue')
)
function Invoke-Gh([string]$what, [string[]]$words, [string]$json) {
    if (-not $Apply) { "would  $what"; return }
    # In a file, and not through a pipe: Windows PowerShell can put a byte-order mark in front of what it pipes into a program, and GitHub refuses that.
    $ownTemp = if ($json) { & "$PSScriptRoot\own-temp.ps1" }
    try {
        if ($json) { $file = "$env:TEMP\github.json"; [IO.File]::WriteAllText($file, $json); $words += '--input', $file }
        & gh @words | Out-Null
    } finally { & "$PSScriptRoot\own-temp.ps1" -Back $ownTemp }
    if ($LASTEXITCODE) { throw "Not done: $what" }
    "ok     $what"
}
foreach ($l in $labels) { Invoke-Gh "label $($l[0])" @('label', 'create', $l[0], '--repo', $Repo, '--color', $l[1], '--description', $l[2], '--force') }
Invoke-Gh 'issues on, wiki off, merged branches go' @('repo', 'edit', $Repo, '--enable-issues', '--enable-wiki=false', '--delete-branch-on-merge')
Invoke-Gh 'pull requests are merged with all their commits' @('repo', 'edit', $Repo, '--enable-merge-commit', '--enable-squash-merge=false', '--enable-rebase-merge=false')
Invoke-Gh 'GitHub refuses a push with a known kind of secret in it' @('repo', 'edit', $Repo, '--enable-secret-scanning', '--enable-secret-scanning-push-protection')
# Not only for the first one: a pull request may change the checks, or bring one with the name of ours.
Invoke-Gh 'checks of a stranger''s pull request wait until one of the authors lets them run' @('api', '-X', 'PUT', "repos/$Repo/actions/permissions/fork-pr-contributor-approval", '-f', 'approval_policy=all_external_contributors')
if ($Protect) {
    # "Offline checks" is the job in .github\workflows\checks.yml, "Builds with the game" what tools\check.ps1 -Report says.
    # strict: checked together with what main is now, as two green branches can break each other.
    Invoke-Gh 'main: only by pull request, with both checks and one review by somebody who didn''t push last, for the owner too' @('api', '-X', 'PUT', "repos/$Repo/branches/main/protection") (ConvertTo-Json -Depth 5 @{
        required_status_checks = @{ strict = $true; contexts = @('Offline checks', 'Builds with the game') }
        required_pull_request_reviews = @{ required_approving_review_count = 1; dismiss_stale_reviews = $true; require_last_push_approval = $true }
        enforce_admins = $true; restrictions = $null; allow_force_pushes = $false; allow_deletions = $false })
}
if (-not $Apply) { 'Nothing was changed. To do it: -Apply' }
