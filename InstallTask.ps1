param([switch]$Elevated)
# Registers a Windows scheduled task that starts MacBar at every sign-in, when the PC is unlocked,
# and re-starts it within 5 minutes if it is ever not running. Works on battery. Never times out.
$ErrorActionPreference = 'Stop'
$exe  = Join-Path $env:LOCALAPPDATA 'MacBar\MacBar.exe'
$user = "$env:USERDOMAIN\$env:USERNAME"

function Install-MacBarTask {
    $action = New-ScheduledTaskAction -Execute $exe -Argument '--auto'
    $t1 = New-ScheduledTaskTrigger -AtLogOn -User $user
    $t2 = New-ScheduledTaskTrigger -Once -At ((Get-Date).AddMinutes(2)) -RepetitionInterval (New-TimeSpan -Minutes 5) -RepetitionDuration (New-TimeSpan -Days 3650)
    $triggers = @($t1, $t2)
    try {
        $cls = Get-CimClass -ClassName MSFT_TaskSessionStateChangeTrigger -Namespace Root/Microsoft/Windows/TaskScheduler
        $t3  = New-CimInstance -CimClass $cls -ClientOnly -Property @{ StateChange = 8; Enabled = $true; UserId = $user }
        $triggers += $t3
    } catch { }
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable `
        -Priority 4 -MultipleInstances IgnoreNew -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 99 -RestartInterval (New-TimeSpan -Minutes 1)
    $principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
    Register-ScheduledTask -TaskName 'MacBar' -Action $action -Trigger $triggers -Settings $settings -Principal $principal -Force | Out-Null
}

try {
    Install-MacBarTask
    Write-Host 'Start-up task installed.'
} catch {
    $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    if (-not $isAdmin -and -not $Elevated) {
        Write-Host 'Asking Windows for permission to set up reliable start-up...'
        try { Start-Process powershell -Verb RunAs -Wait -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Elevated" } catch { Write-Host 'Skipped (permission not given). MacBar will still start from the Startup list.' }
    } else {
        Write-Host 'Could not create the start-up task. MacBar will still start from the Startup list.'
    }
}
