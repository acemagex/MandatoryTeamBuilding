# Takes frames out of a video with what Windows has, without Blender: peek.ps1 <video.mp4> <folder> [-Count 16] [-From 0] [-To <seconds>] [-Width 480]
param([string]$Video, [string]$Folder, [int]$Count = 16, [double]$From = 0, [double]$To = -1, [int]$Width = 480)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime], [Windows.Media.Editing.MediaClip, Windows.Media.Editing, ContentType = WindowsRuntime], [Windows.Media.Editing.MediaComposition, Windows.Media.Editing, ContentType = WindowsRuntime], [Windows.Graphics.Imaging.ImageStream, Windows.Graphics.Imaging, ContentType = WindowsRuntime]
$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
function Wait-Result($Operation, $Type) { $task = $asTask.MakeGenericMethod($Type).Invoke($null, @($Operation)); $task.Wait(); $task.Result }
$file = Wait-Result ([Windows.Storage.StorageFile]::GetFileFromPathAsync((Resolve-Path $Video).Path.Replace('/', '\'))) ([Windows.Storage.StorageFile])
$clip = Wait-Result ([Windows.Media.Editing.MediaClip]::CreateFromFileAsync($file)) ([Windows.Media.Editing.MediaClip])
$whole = New-Object Windows.Media.Editing.MediaComposition; [void][System.Collections.Generic.ICollection[Windows.Media.Editing.MediaClip]].GetMethod('Add').Invoke($whole.Clips, @($clip)); $long = $whole.Duration.TotalSeconds
if ($To -lt 0) { $To = $long - 0.04 }
New-Item -ItemType Directory -Force $Folder | Out-Null
for ($i = 0; $i -lt $Count; $i++) {
    $at = $From + ($To - $From) * $i / [math]::Max(1, $Count - 1)
    $picture = Wait-Result ($whole.GetThumbnailAsync([TimeSpan]::FromSeconds($at), $Width, 0, [Windows.Media.Editing.VideoFramePrecision]::NearestFrame)) ([Windows.Graphics.Imaging.ImageStream])
    $in = [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($picture); $out = [IO.File]::Create((Join-Path (Resolve-Path $Folder) ('{0:d3}.jpg' -f $i))); $in.CopyTo($out); $out.Close(); $in.Close()
}
'{0}: {1:N2} s, {2} frames from {3:N2} to {4:N2} s' -f $Video, $long, $Count, $From, $To
