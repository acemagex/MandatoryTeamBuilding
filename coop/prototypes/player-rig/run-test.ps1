# Spike, not shipped: rehearses run.ps1 without the game, with the real test\run-local.ps1 and tools\deploy.ps1. One small program
# stands for Steam, for the game and for a Minecraft client, by the name it has. About two minutes.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$ownTemp = & "$root\..\tools\own-temp.ps1"
try {
$box = "$env:TEMP\rig-$PID"; $game = "$box\game"; $mod = "$game\BepInEx"; $wrong = 0
New-Item -ItemType Directory -Force "$mod\plugins", "$mod\config", "$mod\ShipCoop", "$game\Shipbreaker_Data\Managed" | Out-Null
[IO.File]::WriteAllText("$box\Stand.cs", @'
using System; using System.Diagnostics; using System.IO; using System.Threading;
class P { static void Main() {
    var file = Process.GetCurrentProcess().MainModule.FileName; var name = Path.GetFileNameWithoutExtension(file); var here = Path.GetDirectoryName(file); var does = File.ReadAllText(Path.Combine(here, "does.txt"));
    if (name == "Steam") { Process.Start(Directory.GetFiles(here, "RigTest*.exe")[0]); return; }
    if (name.StartsWith("Client")) { Thread.Sleep(30000); return; }
    var folder = Path.Combine(here, "BepInEx\\ShipCoop"); File.Delete(Path.Combine(folder, "autotest.txt"));
    File.AppendAllText(Path.Combine(here, "BepInEx\\config\\local.shipcoop.cfg"), "a new setting"); File.WriteAllText(Path.Combine(folder, "suits-rig.png"), "a picture"); File.WriteAllText(Path.Combine(folder, "settings.txt"), "changed");
    if (does == "client") Process.Start(Directory.GetFiles(here, "Client*.exe")[0]);
    Thread.Sleep(does == "plays" ? 4000 : 120000); File.WriteAllText(Path.Combine(folder, "autotest-result.txt"), "DONE");
} }
'@)
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$box\Stand.exe" "$box\Stand.cs"; if ($LASTEXITCODE) { throw 'the stand-in did not compile' }
$process = "RigTest$PID"; foreach ($f in "$process.exe", "Client$process.exe", 'Steam.exe', 'Shipbreaker_Data\Managed\BBI.Unity.Game.dll') { Copy-Item "$box\Stand.exe" "$game\$f" }
[IO.File]::WriteAllText("$box\slots.js", @'
const fs = require('fs'), file = __dirname + '/gap.json', gap = JSON.parse(fs.readFileSync(file)), now = Date.now(); gap.first = gap.first || now; fs.writeFileSync(file, JSON.stringify(gap));
const open = gap.age >= 0 && now < gap.first + gap.closes * 1000, since = new Date(gap.first - gap.age * 60000).toISOString().slice(11, 16), ours = 'a quiet gap for the ShipCoop run (delegating session) (up to 20 min)';
for (const s of ['pack-1 ', 'pack-2 ', 'pack-3 ', 'bare   ', 'bare-2 ', 'build-1', 'build-2', 'build-3']) console.log(`  ${s} ${!open ? 'free' : s === 'build-2' && gap.other ? gap.other : `whole by pid 500 since ${since} UTC (${ours})`}`);
console.log(`  waiting for the whole computer: pid 8 (a timed run (up to 30 min))${gap.collecting ? `; pid 500 (${ours})` : ''}`);
for (const s of ['pack', 'bare', 'build']) console.log(`  waiting for a ${s} slot: pid 7 (run)`); console.log('memory: 20 GB free of 31.1 GB');
'@)
function Try-Run([string]$What, [int]$Code, [string]$Says, [string]$Does = 'plays', [double]$Age = 0, [int]$Closes = 3600, [bool]$Collecting = $false, [string]$Other = '', [string[]]$More = @()) {
    [IO.File]::WriteAllText("$mod\plugins\ShipCoop.dll", 'before'); [IO.File]::WriteAllText("$mod\config\local.shipcoop.cfg", 'settings'); [IO.File]::WriteAllText("$mod\ShipCoop\settings.txt", 'the owner''s'); [IO.File]::WriteAllText("$game\does.txt", $Does)
    @{ age = $Age; closes = $Closes; collecting = $Collecting; other = $Other } | ConvertTo-Json | ForEach-Object { [IO.File]::WriteAllText("$box\gap.json", $_) }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $said = powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\run.ps1" -Game $game -GameProcess $process -Launcher "$game\Steam.exe" -SlotTool "$box\slots.js" -HeavyNames "Client$process" -HeavyGB 0 -NeedGB 0 -SteamApps HKCU:\Software\nothing-like-this @More | Out-String
    $exit = $LASTEXITCODE; $took = [int]$clock.Elapsed.TotalSeconds; $why = @()
    if ($exit -ne $Code) { $why += "exit code $exit" }; if ($said -notmatch $Says) { $why += 'other words' }
    if ([IO.File]::ReadAllText("$mod\plugins\ShipCoop.dll") -ne 'before') { $why += 'the DLL' }; if ([IO.File]::ReadAllText("$mod\config\local.shipcoop.cfg") -ne 'settings') { $why += 'the settings' }; if ([IO.File]::ReadAllText("$mod\ShipCoop\settings.txt") -ne 'the owner''s') { $why += 'the mod''s folder' }
    if ((Get-ChildItem "$mod\ShipCoop" -File).Count -ne 1) { $why += 'files left behind' }
    if (Get-Process $process -ErrorAction SilentlyContinue) { $why += 'the game still runs' }; Get-Process $process, "Client$process" -ErrorAction SilentlyContinue | Stop-Process -Force
    $out = [regex]::Match($said, 'Everything from this run is in (.+?)\r?\n').Groups[1].Value
    if ($out) { if (-not (Test-Path "$out\suits-rig.png")) { $why += 'no picture' }; Remove-Item $out -Recurse -Confirm:$false }
    if ($why) { $script:wrong++ }; '{0}  {1,-44} {2,3} s  {3}' -f $(if ($why) { 'WRONG' } else { 'ok   ' }), $What, $took, $(if ($why) { "$($why -join ', '): $said" } else { [regex]::Match($said, $Says).Value })
}
try {
    Try-Run 'a gap, others queue for the whole computer' 0 'as before'
    Try-Run 'someone opens Minecraft' 3 'Someone wants to play[^\r\n]{0,60}' 'client'
    Try-Run 'the gap closes early' 3 'The gap closed[^\r\n]{0,60}' 'hangs' -Closes 12
    Try-Run 'the game hangs' 0 'as before' 'hangs' -More '-Most', '0.3'
    Try-Run 'the gap still collects its slots' 2 'still waits for the last slots' -Collecting $true
    Try-Run 'the gap is nearly over' 2 'only \d+ minutes of the gap are left' -Age 15
    Try-Run 'no gap' 2 'isn''t open' -Age -1
    Try-Run 'a build beside the gap' 2 'modpack server or build: build-2' -Other 'build by pid 6 since 06:58 UTC (gradle build in X)'
}
finally { Start-Sleep 1; Remove-Item $box -Recurse -Confirm:$false }
if ($wrong) { "$wrong wrong"; exit 1 }; 'All as they should be'
}
finally { & "$root\..\tools\own-temp.ps1" -Back $ownTemp }
