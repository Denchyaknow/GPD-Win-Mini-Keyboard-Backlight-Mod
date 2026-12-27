# MiniGlow · GPD Win Mini 2025 Keyboard Backlight Mod

**Made by Dencho** · Windows 11 x64 · GPD Win Mini **2025** · HX 370

![MiniGlow v1.0.0 showing the service and PawnIO driver running on a GPD Win Mini 2025](Example.png)

Your keyboard has a 30-second attention span. MiniGlow keeps the light on while the display is awake and the lid is open. Turn the keyboard light off with its normal hardware shortcut and MiniGlow leaves it off.

## Quickstart

### Double-click the EXE. Yes, that's the entire menu.

**[Get the Windows installer](https://github.com/Denchyaknow/GPD-Win-Mini-Keyboard-Backlight-Mod/releases/latest/download/MiniGlow-WinMini2025-v1.0.0-x64.exe)** · [Get the ZIP](https://github.com/Denchyaknow/GPD-Win-Mini-Keyboard-Backlight-Mod/releases/latest/download/MiniGlow-WinMini2025-v1.0.0-x64.zip) · [All releases](https://github.com/Denchyaknow/GPD-Win-Mini-Keyboard-Backlight-Mod/releases)

1. [Check your model](#compatibility). Download **one** of the two files. If you chose the ZIP, extract it first.
2. Close other embedded controller (EC) tools and open **`MiniGlow-WinMini2025-v1.0.0-x64.exe`**.
3. Type **I** and press Enter. Confirm with **Y**, press Enter and approve the Windows administrator prompt.
4. Finish the PawnIO wizard if it appears. Once MiniGlow reports **Running**, close setup.

That's it. No tray icon. No scheduled script. No ceremonial arrow-key press every 29 seconds.

> **Already seeing Uninstall?** MiniGlow is already installed. To replace a preview build, use **U** to remove it, then open the same EXE again and choose **I**.

## Pick a download

| File in the release | What you get |
| --- | --- |
| **MiniGlow-WinMini2025-v1.0.0-x64.exe** | The standalone installer and uninstaller. The service is embedded inside. |
| **MiniGlow-WinMini2025-v1.0.0-x64.zip** | The same EXE plus this guide. Useful for keeping a copy. |
| **SHA256SUMS.txt** | SHA-256 checksums for both downloads. |
| Source code | For developers. The ready-to-run installer is in Releases. |

The installer is an unsigned community build. Download it from this project's release page. To check a download, run `Get-FileHash .\MiniGlow-WinMini2025-v1.0.0-x64.exe` in PowerShell in the download folder and compare it with the corresponding entry in `SHA256SUMS.txt`.

## Compatibility

This build deliberately supports **one** configuration. Check System Information (`msinfo32`) for the system model, processor and BIOS version before installing.

| Component | Supported |
| --- | --- |
| Device | GPD Win Mini **2025**, model **G1617-02** |
| Processor | AMD Ryzen AI 9 HX 370 |
| BIOS | 2.08 |
| Controller | ITE IT5570, revision byte 2 |
| Windows | Windows 11 x64, standard C drive and Program Files paths |

Developed on a white 2025 Mini. Color isn't used for detection. Other years, processors and firmware revisions are unverified. Setup checks the model, processor and BIOS. The service checks the controller and register values before changing the timer.

**Please read before installing.** MiniGlow uses a kernel driver to communicate with the EC. Close utilities that directly access the EC, including fan-control tools and older MiniGlow prototypes. Tools that ignore the shared hardware lock could interfere with a transaction. If you depend on another utility for safe cooling, don't run them together. This is an independent project with no affiliation to GPD.

## Installation and everyday use

Use the same installer to check status at any time. **Q** exits without making changes. Setup only offers the action that applies to your current installation and asks for confirmation before changing anything.

| What happens | What to expect |
| --- | --- |
| Windows starts | One silent service, `MiniGlow2025`, starts automatically before sign-in. |
| Display awake, lid open | An enabled backlight keeps its chosen dim or bright setting. |
| Display off or lid closed | MiniGlow asks the controller to blank the light. The lid takes priority even with an external display. |
| Display wakes, lid open | MiniGlow refreshes the timer again if lighting is enabled. |
| Keyboard light manually disabled | It stays disabled. Use your normal hardware shortcut to turn it on. |

The controller can take about a second to change the light after a timer update. Power notifications and firmware timing vary. Keeping the light on uses additional battery power.

First installation requires administrator approval and internet access. Setup fetches a pinned [LpcIO module](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/c1b6a530f7f29ed8a9028639184ef9ddc02e038f/LibreHardwareMonitorLib/Resources/PawnIo/LpcIO.bin) and, if necessary, the official [PawnIO 2.2.0 installer](https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0). It checks both downloads against the SHA-256 values in [Setup.cs](src/Setup.cs). It installs the service executable and LpcIO module under `C:\Program Files\MiniGlow2025`.

**Privacy.** The service does not read, hook, record or simulate keystrokes. It doesn't run a sign-in helper or open a console. It has no telemetry, network downloads or activity log. Only setup downloads dependencies.

## Uninstall

Remember that one EXE? It has a second job.

1. Open **`MiniGlow-WinMini2025-v1.0.0-x64.exe`** again. If you deleted it, download it again.
2. Type **U**, press Enter, confirm with **Y** and approve Windows' prompt.
3. Close setup. The service and its files are removed. The firmware resumes its normal timeout.

The shared PawnIO driver stays installed for other apps. If nothing else uses it, you can remove it separately in **Settings → Apps → Installed apps**.

## Why this exists

The backlight on our Mini would go dark halfway through reading something. Sending Scroll Lock from Windows didn't help. Pressing the physical Fn key did. That led us to [StevenRCE0's Linux driver](https://github.com/StevenRCE0/gpd-win-mini-ec) and [khant14's Windows experiment](https://github.com/khant14/gpd-win-mini-ec/blob/main/windows/gpd-kbd-backlight.ps1).

We measured a 30-second countdown on a 2025 Mini and tested refreshing it from Windows. The controller already handles physical keypresses. MiniGlow only needs to maintain that timer. We tried a keyboard shortcut during development and removed it to keep the final service small and independent of keyboard input.

The native service uses [PawnIO](https://pawnio.eu/) under the shared ISA bus mutex. It checks the brightness target at `0x03E2` and refreshes the timer at `0x03E1` to 30 seconds when 15 or fewer remain. During normal use it checks every seven seconds. Display and lid notifications wake it immediately. It doesn't flash firmware or write to the brightness, fan or PWM registers.

## Troubleshooting

- **Setup says unsupported.** Check the exact model, CPU and BIOS above. Don't override detection or change firmware just to try the mod.
- **Service running, keys dark.** Turn on the keyboard backlight using the hardware shortcut, open the lid, keep the display awake and wait a few seconds.
- **Setup fails or the service stops.** Close other EC utilities, check PawnIO in setup and look for Service Control Manager events under Windows Event Viewer → System. If PawnIO needs a restart, reboot and run setup again.
- **Testing a release.** Leave the keyboard untouched for 90 seconds, try both brightness levels, then test display-off, lid-close, wake and a reboot. Please report the model, BIOS, brightness and the exact step that failed. Leave serial numbers and personal information out of reports.

## Build from source

On Windows x64, install [Zig 0.14.1](https://ziglang.org/download/) and use Windows PowerShell with the .NET Framework 4.x compiler. Run `.\Build.ps1` from the repository root, or supply `-Zig 'C:\path\to\zig.exe'`.

The build runs the mock controller and timer tests, compiles the windowless service, checks for keyboard-input imports, embeds the service in the console installer and checks the installer panels. Release files go to `dist\`. Use the installer's `--preview` switch to view sample screens without installing anything.
