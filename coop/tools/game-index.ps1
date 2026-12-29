# Lists Hardspace Shipbreaker's types, methods, fields and properties into
# reference\game-index\<assembly>.txt, sorted, one member per line, so a session
# can confirm a name or signature before patching it. Uses the Mono.Cecil that
# BepInEx ships in BepInEx\core: nothing to install. Only reads the game folder.
#
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\game-index.ps1 [-Game <game folder>] [-Out <folder>]
# The game folder defaults to the one in this PC's .claude\game-watch.json, else Steam's default.
# Regenerate after every game or BepInEx update (reference\ is git-ignored: each PC makes its own).
param([string]$Game, [string]$Out)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $Out) { $Out = Join-Path $root 'reference\game-index' }
if (-not $Game) {
    $watch = Join-Path $root '.claude\game-watch.json'
    if (Test-Path $watch) {
        $first = (Get-Content $watch -Raw -Encoding UTF8 | ConvertFrom-Json).logs[0].path
        # A template's "<GAME_DIR>" placeholder is not a folder: ignore it.
        if ($first -match '^([^<>]*)[\\/]BepInEx[\\/]LogOutput\.log$') { $Game = $Matches[1] -replace '/', '\' }
    }
}
if (-not $Game) { $Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker' }
$managed = Join-Path $Game 'Shipbreaker_Data\Managed'
$cecil = Join-Path $Game 'BepInEx\core\Mono.Cecil.dll'
if (-not (Test-Path $managed)) { throw "game-index: no Shipbreaker_Data\Managed in $Game (pass -Game)" }
if (-not (Test-Path $cecil)) { throw "game-index: no BepInEx\core\Mono.Cecil.dll in $Game (is BepInEx installed?)" }
# Loaded from its bytes: BepInEx unpacked from a downloaded zip keeps the "from the internet"
# mark, and .NET then refuses to load the file by path (0x80131515).
[void][Reflection.Assembly]::Load([IO.File]::ReadAllBytes($cecil))

function Get-Access($m) {
    if ($m.IsPublic) { return 'public' }
    if ($m.IsFamily -or $m.IsFamilyOrAssembly) { return 'protected' }
    if ($m.IsAssembly) { return 'internal' }
    return 'private'
}

New-Item -ItemType Directory -Force $Out | Out-Null
$files = Get-ChildItem $managed -Filter *.dll | Where-Object { $_.Name -match '^(BBI\.|Carbon\.|Assembly-CSharp\.dll$)' } | Sort-Object Name
$total = 0
foreach ($f in $files) {
    $asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($f.FullName)
    $lines = New-Object 'System.Collections.Generic.List[string]'
    $types = 0
    foreach ($t in $asm.MainModule.GetTypes()) {
        if ($t.Name -eq '<Module>') { continue }
        $types++
        $tn = $t.FullName
        $kind = if ($t.IsInterface) { 'interface' } elseif ($t.IsEnum) { 'enum' } elseif ($t.IsValueType) { 'struct' } else { 'class' }
        $base = if ($t.BaseType) { ' : ' + $t.BaseType.FullName } else { '' }
        $lines.Add("$tn`t$kind$base")
        foreach ($m in $t.Methods) {
            $ps = ($m.Parameters | ForEach-Object { $_.ParameterType.FullName + ' ' + $_.Name }) -join ', '
            $static = if ($m.IsStatic) { 'static ' } else { '' }
            $lines.Add("$tn`tmethod $(Get-Access $m) $static$($m.ReturnType.FullName) $($m.Name)($ps)")
        }
        foreach ($fd in $t.Fields) {
            $static = if ($fd.IsStatic) { 'static ' } else { '' }
            $lines.Add("$tn`tfield $(Get-Access $fd) $static$($fd.FieldType.FullName) $($fd.Name)")
        }
        foreach ($p in $t.Properties) {
            $acc = @(); if ($p.GetMethod) { $acc += 'get' }; if ($p.SetMethod) { $acc += 'set' }
            $lines.Add("$tn`tproperty $($p.PropertyType.FullName) $($p.Name) { $($acc -join '; ') }")
        }
    }
    $sorted = $lines.ToArray()
    [Array]::Sort($sorted, [StringComparer]::Ordinal)
    [IO.File]::WriteAllLines((Join-Path $Out ($f.BaseName + '.txt')), $sorted)
    $asm.Dispose()
    $total += $sorted.Length
    '{0}: {1} types, {2} lines' -f $f.Name, $types, $sorted.Length
}
'game-index: {0} assemblies, {1} lines in {2}' -f $files.Count, $total, $Out
