# Installs HideClockPopup for the current user and starts it at every sign-in.
# No administrator rights needed. Run it again at any time to update.
#
#   irm https://raw.githubusercontent.com/Stepl0l/HideClockPopup/main/install.ps1 | iex

& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    $file = 'HideClockPopup.exe'
    $task = 'Hide clock popup'
    $source = 'https://raw.githubusercontent.com/Stepl0l/HideClockPopup/main'
    $folder = Join-Path $env:LOCALAPPDATA 'Programs\HideClockPopup'
    $target = Join-Path $folder $file

    # Stop a copy that is already running, so its file can be replaced.
    if (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue) { Stop-ScheduledTask -TaskName $task }
    Get-Process -Name 'HideClockPopup' -ErrorAction SilentlyContinue | ForEach-Object { $_.Kill(); [void]$_.WaitForExit(5000) }

    New-Item -ItemType Directory -Force $folder | Out-Null
    $local = if ($PSScriptRoot) { Join-Path $PSScriptRoot $file }
    if ($local -and (Test-Path -LiteralPath $local)) {
        Copy-Item -LiteralPath $local $target -Force
    } else {
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest "$source/$file" -OutFile $target -UseBasicParsing
    }
    Unblock-File -LiteralPath $target

    $action = New-ScheduledTaskAction -Execute "`"$target`""
    $triggers = New-ScheduledTaskTrigger -AtLogOn -User "$env:USERDOMAIN\$env:USERNAME"
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero)
    Register-ScheduledTask -TaskName $task -Action $action -Trigger $triggers -Settings $settings -Description 'Hides the date and time popup shown when hovering the taskbar clock. Starts at sign-in.' -Force | Out-Null
    Start-ScheduledTask -TaskName $task

    Write-Host 'Done. The taskbar clock no longer shows its hover popup.' -ForegroundColor Green
    Write-Host "Installed in $folder"
}
