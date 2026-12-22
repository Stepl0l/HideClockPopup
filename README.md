# HideClockPopup

Hides the small date and time popup that appears when you rest the pointer on the
Windows 11 taskbar clock.

- Clicking and right-clicking the clock work as usual.
- The popups of the other taskbar icons still appear.
- It uses about 11 MB of memory.

## Usage

Download `HideClockPopup.exe` and run it. There is no installer and no window: it just
starts working after a few seconds.

The app isn't code-signed, so Windows may show a SmartScreen warning the first time you
run it.

## Start it at sign-in

Save `HideClockPopup.exe` somewhere permanent, set the path in the first line, and run
this in PowerShell:

```powershell
$app = "$HOME\Documents\HideClockPopup\HideClockPopup.exe"

$action = New-ScheduledTaskAction -Execute "`"$app`""
$trigger = New-ScheduledTaskTrigger -AtLogOn -User "$env:USERDOMAIN\$env:USERNAME"
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
    -ExecutionTimeLimit ([TimeSpan]::Zero)
Register-ScheduledTask -TaskName "Hide clock popup" -Action $action -Trigger $trigger -Settings $settings
Start-ScheduledTask -TaskName "Hide clock popup"
```

It does not need administrator rights.

## Remove it

```powershell
Stop-ScheduledTask -TaskName "Hide clock popup"
Unregister-ScheduledTask -TaskName "Hide clock popup"
```

Then delete the file. If you started it by hand, end `HideClockPopup.exe` in Task Manager.

## Build from source

Run `build.bat`. It uses the C# compiler that comes with .NET Framework, so there is
nothing else to install. The app is a single file, `HideClockPopup.cs`.

## How it works

Windows announces when a popup window is shown. If that popup belongs to the taskbar and
the pointer is on the clock, the app hides it. It does not hook the mouse, change any
setting, or use the network.

## Good to know

- **Windows not in English?** It finds the clock by its name, which starts with "Clock" in
  English. Change `ClockName` at the top of `HideClockPopup.cs` and build it again.
- **It relies on how the Windows 11 taskbar is built**, so a Windows update could stop it
  working. The popup then simply comes back.
- It looks for clocks on every taskbar, but has only been tested on the main one.
