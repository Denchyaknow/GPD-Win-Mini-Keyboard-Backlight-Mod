# MiniGlow · GPD Win Mini 2025 & 2024 Keyboard Backlight Mod

Keeps the keyboard lit while the screen is awake. Close the lid or turn off the screen and the light goes out.

**[Download MiniGlow v1.2.0 for Windows x64](https://github.com/Denchyaknow/GPD-Win-Mini-Keyboard-Backlight-Mod/releases/download/v1.2.0/MiniGlow-v1.2.0-x64.exe)** · [ZIP](https://github.com/Denchyaknow/GPD-Win-Mini-Keyboard-Backlight-Mod/releases/download/v1.2.0/MiniGlow-v1.2.0-x64.zip) · [Release notes](https://github.com/Denchyaknow/GPD-Win-Mini-Keyboard-Backlight-Mod/releases/tag/v1.2.0)

![MiniGlow setup menu](Example.png)

## Quick start

**2024 Mini owners** can now try setup. The [Linux driver](https://github.com/StevenRCE0/gpd-win-mini-ec) verified the timer on that model. Windows testing is still needed.

1. Close other hardware utilities. Run the EXE, press **1** to install and approve setup. Upgrading? Uninstall the old version first.
2. Turn on the backlight. Press **Enter** on the built-in keyboard and leave it alone for 32 seconds.
3. Press **Y** only if the light went out after about 30 seconds. Setup checks that the keypress restarted the timer.

Reopen the EXE to toggle (**2**) or uninstall (**1**). After a BIOS change, reinstall to repeat the check. Setup needs internet and leaves [PawnIO](https://pawnio.eu/) installed.

**Other devices are experimental.** Only try this if you've verified an IT5570 on ports `0x4E/0x4F` with timer `0x03E1` and brightness `0x03E2`. Even probing unrelated hardware can change settings or cause damage.

Build from source with Zig 0.14.1 and `.\Build.ps1` on x64 Windows. Packages go in `dist`.

Made by **Dencho**. This Windows service uses StevenRCE0’s timer method and the PawnIO approach from [khant14’s PowerShell script](https://github.com/khant14/gpd-win-mini-ec/blob/main/windows/gpd-kbd-backlight.ps1).
