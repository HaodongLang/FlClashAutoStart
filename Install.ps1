$ErrorActionPreference='Stop'
$folder='D:\Apps\FlClashAutoStart'
$exe=Join-Path $folder 'FlClashAutoStart.exe'
$name='FlClashAutoStart'
$who=[Security.Principal.WindowsIdentity]::GetCurrent()
$sid=$who.User.Value
if(!(Test-Path -LiteralPath 'D:\FlClash\FlClash.exe' -PathType Leaf)){throw 'Missing D:\FlClash\FlClash.exe'}
if(!(Test-Path -LiteralPath 'D:\Apps')){New-Item -ItemType Directory -Path 'D:\Apps' | Out-Null}
if((Get-Item -LiteralPath 'D:\Apps').Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected Apps path'}
$t=Get-ScheduledTask -TaskName $name -TaskPath '\' -ErrorAction SilentlyContinue
if($t -and ($t.Actions.Execute -ne $exe -or $t.State -eq 'Running')){throw 'Task name in use or task running'}
$watchName='FlClashFixedNode'
$w=Get-ScheduledTask -TaskName $watchName -TaskPath '\' -ErrorAction SilentlyContinue
if($w -and ($w.Actions.Execute -ne $exe -or $w.Actions.Arguments -ne '--watch-node')){throw 'Watcher task name in use'}
if(!(Test-Path -LiteralPath $folder)){
    New-Item -ItemType Directory -Path $folder | Out-Null
    $acl=Get-Acl -LiteralPath $folder
    $acl.SetAccessRuleProtection($true,$false)
    foreach($id in @($sid,'S-1-5-18','S-1-5-32-544')){
        $principal=[Security.Principal.SecurityIdentifier]::new($id)
        $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($principal,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
    }
    Set-Acl -LiteralPath $folder -AclObject $acl
}elseif((Get-Item -LiteralPath $folder).Attributes -band [IO.FileAttributes]::ReparsePoint -or !(Test-Path -LiteralPath $exe -PathType Leaf)){
    throw 'Unexpected installation folder'
}
if($w -and $w.State -eq 'Running'){
    Stop-ScheduledTask -InputObject $w
    Start-Sleep -Seconds 1
}
foreach($item in 'FlClashAutoStart.exe','Uninstall.ps1','README.txt'){
    $source=Join-Path $PSScriptRoot $item
    $dest=Join-Path $folder $item
    Copy-Item -LiteralPath $source -Destination $dest -Force
    if((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $dest).Hash){throw 'File verification failed'}
}
$check=Start-Process -FilePath $exe -ArgumentList '--prepare' -WorkingDirectory $folder -PassThru -Wait -WindowStyle Hidden
if($check.ExitCode -ne 0){throw 'Verify FlClash profile, system proxy on and built-in auto launch off'}
$action=New-ScheduledTaskAction -Execute $exe -WorkingDirectory $folder
$trigger=New-ScheduledTaskTrigger -AtLogOn -User $sid
$principal=New-ScheduledTaskPrincipal -UserId $sid -LogonType Interactive -RunLevel Limited
$options=New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable
Register-ScheduledTask -TaskName $name -TaskPath '\' -Action $action -Trigger $trigger -Principal $principal -Settings $options -Description 'Wait for internet and campus sign-in before starting FlClash once per logon.' -Force | Out-Null
$watchAction=New-ScheduledTaskAction -Execute $exe -WorkingDirectory $folder -Argument '--watch-node'
$watchOptions=New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)
Register-ScheduledTask -TaskName $watchName -TaskPath '\' -Action $watchAction -Trigger $trigger -Principal $principal -Settings $watchOptions -Description 'Restore the fixed Singapore node after FlClash exits. Does not launch the app.' -Force | Out-Null
Start-ScheduledTask -TaskName $watchName -TaskPath '\'
Write-Output 'Installed FlClashAutoStart.'
