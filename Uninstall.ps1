$ErrorActionPreference='Stop'
$folder='D:\Apps\FlClashAutoStart'
$exe=Join-Path $folder 'FlClashAutoStart.exe'
if(!(Test-Path -LiteralPath $exe -PathType Leaf)){return}
foreach($path in 'D:\Apps',$folder,$exe){
    if((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected installation path'}
}
$task=Get-ScheduledTask -TaskName 'FlClashAutoStart' -TaskPath '\' -ErrorAction SilentlyContinue
if($task -and $task.Actions.Execute -ne $exe){throw 'Task path mismatch'}
if(Get-Process -Name FlClash -ErrorAction SilentlyContinue){throw 'Quit FlClash from its tray menu before uninstalling to restore the two original settings.'}
$watch=Get-ScheduledTask -TaskName 'FlClashFixedNode' -TaskPath '\' -ErrorAction SilentlyContinue
if($watch -and ($watch.Actions.Execute -ne $exe -or $watch.Actions.Arguments -ne '--watch-node')){throw 'Watcher path mismatch'}
if($watch){
    Stop-ScheduledTask -InputObject $watch
    Start-Sleep -Seconds 1
}
if($task){
    Stop-ScheduledTask -InputObject $task
    Start-Sleep -Seconds 1
}
$r=Start-Process -FilePath $exe -ArgumentList '--restore' -WorkingDirectory $folder -PassThru -WindowStyle Hidden -Wait
if($r.ExitCode -ne 0){throw 'Unable to restore original settings. Files retained.'}
if($task){Unregister-ScheduledTask -InputObject $task -Confirm:$false}
if($watch){Unregister-ScheduledTask -InputObject $watch -Confirm:$false}
foreach($item in 'status.txt','node-status.txt','original-flags.txt','session.txt','FlClashAutoStart.exe','README.txt','Uninstall.ps1'){
    $file=Join-Path $folder $item
    if(Test-Path -LiteralPath $file -PathType Leaf){Remove-Item -LiteralPath $file -Force}
}
if(!(Get-ChildItem -LiteralPath $folder -Force)){Remove-Item -LiteralPath $folder}
Write-Output 'FlClashAutoStart uninstalled.'
