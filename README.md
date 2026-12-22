# HideClockPopup

Hides the small date and time popup that appears when you rest the pointer on the
Windows 11 taskbar clock.

- Clicking and right-clicking the clock work as usual.
- The popups of the other taskbar icons still appear.
- It uses about 13 MB of memory.

![Before and after](before-after.png)

## Install

Open PowerShell (press Start and type `powershell`), paste this line and press Enter:

```powershell
irm https://raw.githubusercontent.com/Stepl0l/HideClockPopup/main/install.ps1 | iex
```

That's it. It starts right away, and again every time you sign in. It does not need administrator rights. Run the same line again to update.

The line downloads [install.ps1](install.ps1) from this repo and runs it, so you can read
it first. It puts `HideClockPopup.exe` in `%LOCALAPPDATA%\Programs\HideClockPopup` and adds a
scheduled task that starts it.

If you downloaded this repo as a ZIP instead, extract it, open PowerShell in that folder
and run `powershell -ExecutionPolicy Bypass -File .\install.ps1`.

## Uninstall

```powershell
irm https://raw.githubusercontent.com/Stepl0l/HideClockPopup/main/uninstall.ps1 | iex
```

## Run it without installing

Download `HideClockPopup.exe` and run it. There is no window: it just starts working after a few
seconds. To stop it, end it in Task Manager.

The app isn't code-signed, so Windows may show a SmartScreen warning.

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
