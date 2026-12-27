# GPD Win Mini Keyboard Backlight Mod

> I just wanted my keyboard backlight to stay on. Made this, hope it helps someone.

**[Download MiniGlow for Windows](https://github.com/Denchyaknow/GPD-Win-Mini-Keyboard-Backlight-Mod/releases/download/v0.2.0/MiniGlow-0.2.0-win-x64.zip)** · [Compatibility](#compatibility) · [Uninstall](#uninstall) · [How it works](#how-it-works)

## Quickstart

### DOUBLE-CLICK `START HERE.bat`

That's the menu. That's also the installer. Yes, the uninstaller is in there too. The other files have jobs. Please let them get on with it.

1. Download the ZIP above and **extract everything** to one folder.
2. Turn on the keyboard backlight and close other embedded controller (EC) tools, including any old MiniGlow console.
3. Double-click **`START HERE.bat`**. Choose **1**, then **Y**. Approve the administrator prompt and finish PawnIO setup if it opens.
4. Look for **Running** beside both PawnIO and MiniGlow. Press **Q** to close the menu. Leave the keyboard untouched for a minute with the screen awake.

No command window needs to stay open. Windows starts a single MiniGlow service at boot. There is no hotkey, keyboard polling, tray icon or sign-in helper.

## Compatibility

**Experimental community project. Unaffiliated with GPD.** The first build deliberately accepts one hardware profile.

| Component | Supported profile |
| --- | --- |
| Device | GPD Win Mini 2025, G1617-02 |
| CPU | AMD Ryzen AI 9 HX 370 |
| System BIOS | 2.08 |
| EC | IT5570, revision byte 2 |
| OS | Windows 11 x64, standard C drive and Program Files paths |

The original console prototype kept the light on during testing on a white 2025 Mini. On that device we measured a 30-second countdown and a dim setting of 127. The native service installed and started on that Mini. Menu commands switched the saved mode off and back on. We measured the keyboard output switching off and on during a timer test. Full display, lid, resume and reboot tests are still pending. See the [test checklist](TESTING.md).

**Hardware caution** — This uses a kernel driver to reach the EC. A conflicting hardware utility can interrupt an address operation and redirect a write. Close fan-control and EC-monitoring programs first. If you rely on another utility for safe cooling, don't run these together. Never remove the model checks just to try a different device.

## Controls

| Action | Result |
| --- | --- |
| **2** in the menu | Switch between always-on and the stock timeout |
| **R** | Refresh driver, service and saved mode status |
| **3 / 4** | Start / stop until restart |
| Hardware backlight shortcut | Still controls off, dim and bright |
| **Q** | Close the menu without stopping the service |

The menu saves your choice across restarts for all users. Press **Q** after choosing a mode. There is no confirmation flash.

**Always-on** refreshes the timer while the lid is open and the display is on or dimmed. **Stock** lets the normal timeout return. Both modes request darkness on display-off or lid-close. A closed lid takes priority even with an external monitor. A manually disabled keyboard light stays disabled. Expect a little extra battery use with the light on.

## Installation

Run **`START HERE.bat` → 1** for a first install or update. Administrator access and an internet connection are needed for initial setup. The menu runs Windows PowerShell with a process-only RemoteSigned policy. It does not change your permanent policy. If Windows marks the downloaded script as remote, review the package and your organization's signing requirements before proceeding.

The menu checks the model, runs the native self-test, verifies the executable hash and downloads the pinned [LpcIO module](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/c1b6a530f7f29ed8a9028639184ef9ddc02e038f/LibreHardwareMonitorLib/Resources/PawnIo/LpcIO.bin). If absent, it offers the official [PawnIO 2.2.0 installer](https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0). Downloads are checked against SHA-256 values in [Menu.ps1](Menu.ps1). The community executable itself is unsigned. Review the source before granting admin rights.

| What gets installed | Where |
| --- | --- |
| Automatic LocalSystem service | `MiniGlow2025` in Services, dependent on PawnIO |
| Native EXE and LpcIO module | `C:\Program Files\MiniGlow2025` |
| Mode preference | `HKLM\Software\MiniGlow2025\AlwaysOn` |

The service runs before sign-in. It does not download updates, send telemetry or write polling logs. Updating from 0.1.x removes MiniGlow’s old shortcut helper and its startup entry.

## Uninstall

**You guessed it. Double-click `START HERE.bat` again.** Choose **5**, then **Y**. This removes MiniGlow's service, preference and installed files. The stock countdown resumes. You can delete the extracted folder afterward.

**PawnIO stays installed** because other tools may need it. If nothing else uses it, remove it separately in Windows Settings → Apps → Installed apps.

## How it works

This started with a very small laptop and a very large number of unnecessary arrow-key presses. A Windows Scroll Lock experiment didn't keep the keys lit. Pressing the Mini's physical Fn key did. That led us to [StevenRCE0's Linux driver](https://github.com/StevenRCE0/gpd-win-mini-ec), which identifies the countdown, and [khant14's Windows experiment](https://github.com/khant14/gpd-win-mini-ec/blob/main/windows/gpd-kbd-backlight.ps1), which showed a route through [PawnIO](https://pawnio.eu/).

We built a Windows console probe, watched the timer count down, and tested refreshing it. MiniGlow packages that behavior as a native C service. It listens for Windows display, lid and suspend notifications, checks the controller identity, and uses the shared ISA mutex around transactions. While always-on is active it checks every seven seconds. With the screen awake in stock mode it waits for an event instead of polling. It requests 30 seconds at 15 or less and zero for blanking. It only targets the countdown byte at `0x03E1`. Brightness at `0x03E2` is read-only here. No BIOS flashing, fan adjustments, PWM overrides or simulated typing.

## Build and troubleshooting

- **No setup required to build if you already have Zig 0.14.1 on PATH.** Run `./Build.ps1` from PowerShell in the project folder. It compiles [src/MiniGlow.c](src/MiniGlow.c) and runs the hardware-free checks. A changed build needs a reviewed hash update in the menu.
- **Service stops immediately** — Check the exact profile above, close the prototype and conflicting tools, then try **3**. Check Windows Event Viewer → System → Service Control Manager.
- **Light stays off** — Enable the keyboard light with its hardware shortcut first. Check the mode with **R**, then try **2**.
- **Reporting a problem** — Include the model, BIOS, brightness, menu state and which [test step](TESTING.md) failed. Please leave out serial numbers and credentials.
