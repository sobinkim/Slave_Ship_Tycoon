$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Storage.StorageFile, Windows.Storage, ContentType=WindowsRuntime]
$null = [Windows.Media.Editing.MediaClip, Windows.Media.Editing, ContentType=WindowsRuntime]
function Await-Result($Operation, $ResultType) {
 $method = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
 $task = $method.MakeGenericMethod($ResultType).Invoke($null, @($Operation))
 $task.Wait()
 $task.Result
}
$videoPath = 'C:\Users\sobin\AppData\Local\Packages\Microsoft.ScreenSketch_8wekyb3d8bbwe\TempState\Recordings\20261027-1439-31.5868228.mp4'
$file = Await-Result ([Windows.Storage.StorageFile]::GetFileFromPathAsync($videoPath)) ([Windows.Storage.StorageFile])
$clip = Await-Result ([Windows.Media.Editing.MediaClip]::CreateFromFileAsync($file)) ([Windows.Media.Editing.MediaClip])
Write-Output ('Duration: ' + $clip.OriginalDuration)
$composition = New-Object Windows.Media.Editing.MediaComposition
[System.Collections.Generic.ICollection[Windows.Media.Editing.MediaClip]].GetMethod("Add").Invoke($composition.Clips, @($clip))
foreach ($second in @(1,4,8)) {
 $op = $composition.GetThumbnailAsync([TimeSpan]::FromSeconds($second), 720, 0, [Windows.Media.Editing.VideoFramePrecision]::NearestFrame)
 $stream = Await-Result $op ([Windows.Graphics.Imaging.ImageStream, Windows.Graphics.Imaging, ContentType=WindowsRuntime])
 $reader = [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($stream)
 $target = [System.IO.File]::Create((Join-Path (Get-Location) "Artifacts/QA/BossCinematics/Reference-$second.jpg"))
 $reader.CopyTo($target)
 $target.Dispose(); $reader.Dispose()
}




