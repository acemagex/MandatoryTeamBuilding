# Puts the frames of a folder on one sheet: tile.ps1 <folder> <out.png> [-Columns 6]
param([string]$Folder, [string]$Out, [int]$Columns = 6)
Add-Type -AssemblyName System.Drawing
$files = Get-ChildItem $Folder -Filter *.jpg | Sort-Object Name; $first = [System.Drawing.Image]::FromFile($files[0].FullName); $w = $first.Width; $h = $first.Height; $first.Dispose()
$sheet = New-Object System.Drawing.Bitmap ($w * $Columns), ($h * [int][Math]::Ceiling($files.Count / $Columns)); $g = [System.Drawing.Graphics]::FromImage($sheet); $i = 0
foreach ($f in $files) { $p = [System.Drawing.Image]::FromFile($f.FullName); $g.DrawImage($p, ($i % $Columns) * $w, [int][Math]::Floor($i / $Columns) * $h, $w, $h); $p.Dispose(); $i++ }
$g.Dispose(); $sheet.Save($Out); $sheet.Dispose()
