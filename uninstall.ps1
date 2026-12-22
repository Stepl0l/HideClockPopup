# Removes HideClockPopup for the current user.
#
#   irm https://raw.githubusercontent.com/Stepl0l/HideClockPopup/main/uninstall.ps1 | iex

& {
    $ErrorActionPreference = 'Stop'
    $task = 'Hide clock popup'
    $folder = Join-Path $env:LOCALAPPDATA 'Programs\HideClockPopup'
    $target = Join-Path $folder 'HideClockPopup.exe'

    if (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue) {
        Stop-ScheduledTask -TaskName $task
        Unregister-ScheduledTask -TaskName $task -Confirm:$false
    }
    Get-Process -Name 'HideClockPopup' -ErrorAction SilentlyContinue | ForEach-Object { $_.Kill(); [void]$_.WaitForExit(5000) }

    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Force }
    # Only remove the folder if nothing else was put in it.
    if ((Test-Path -LiteralPath $folder) -and -not (Get-ChildItem -LiteralPath $folder -Force)) { Remove-Item -LiteralPath $folder }

    Write-Host 'Removed. The clock popup is back.' -ForegroundColor Green
}
