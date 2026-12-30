# Makes the takes in sounds\ out of the untouched downloads, by the cut list in tools\sounds\Cuts.cs. Run it after a change to that
# list, listen, and commit what changed. The build takes them from sounds\, so nobody else needs the downloads.
#
#   tools\sounds.ps1                          downloads in local\sounds\ of the main folder
#   tools\sounds.ps1 -Downloads <folder>      somewhere else
#
# Sound 4 is an MP3 and sound 7 is OGG: Blender turns those into WAV, once. Nothing is downloaded here. The list of what they are,
# with their addresses: docs\design\sound-and-ui-sounds.md. How the mod plays them: docs\sounds.md.
param([string]$Downloads = '', [string]$Blender = "$env:ProgramFiles\Blender Foundation\Blender 5.1\blender.exe")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$ownTemp = & "$PSScriptRoot\..\..\tools\own-temp.ps1"
try {
if (-not $Downloads) { $Downloads = Join-Path (Split-Path (git -C $root rev-parse --path-format=absolute --git-common-dir) -Parent) 'local\sounds' }
if (-not (Test-Path -LiteralPath $Downloads)) { throw "The downloads aren't in $Downloads. Which they are: docs\design\sound-and-ui-sounds.md" }

$decoded = Join-Path $root 'local\sounds\decoded'   # git ignores it
if (@(Get-ChildItem -LiteralPath $decoded -Filter *.wav -ErrorAction SilentlyContinue).Count -ne 26) {
    if (-not (Test-Path -LiteralPath $Blender)) { throw "Sound 4 and 7 need Blender's decoder, and it isn't in $Blender (pass -Blender)" }
    & $Blender --background --factory-startup --python-exit-code 1 --python "$PSScriptRoot\sounds\decode.py" -- $Downloads $decoded | Where-Object { $_ -like 'DECODED*' }
    if ($LASTEXITCODE) { throw 'Decoding failed' }
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = $env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = $env:DOTNET_NOLOGO = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
dotnet build "$PSScriptRoot\sounds\MakeSounds.csproj" --configuration Release --no-incremental -nodeReuse:false -verbosity:quiet
if ($LASTEXITCODE) { throw 'MakeSounds did not compile' }
& "$root\test\obj\MakeSounds.exe" $Downloads $decoded "$root\sounds" "$root\reference\assets.csv"
if ($LASTEXITCODE) { throw 'The takes were not made' }
}
finally { & "$PSScriptRoot\..\..\tools\own-temp.ps1" -Back $ownTemp }
