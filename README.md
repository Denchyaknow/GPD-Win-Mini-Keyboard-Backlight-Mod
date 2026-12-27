# MiniGlow · GPD Win Mini 2025 & 2024 Keyboard Backlight Mod

Keeps the keyboard lit while the screen is awake. Close the lid or turn off the screen and the light goes out.

**[Stable EXE](https://github.com/Denchyaknow/GPD-Win-Mini-Keyboard-Backlight-Mod/releases/download/v1.1.0/MiniGlow-WinMini2025-v1.1.0-x64.exe)** · [ZIP](https://github.com/Denchyaknow/GPD-Win-Mini-Keyboard-Backlight-Mod/releases/download/v1.1.0/MiniGlow-WinMini2025-v1.1.0-x64.zip) · v1.1.0 for the 2025 HX 370, BIOS 2.08 only

![MiniGlow setup menu](Example.png)

## Trying v1.2.0

The [Linux driver](https://github.com/StevenRCE0/gpd-win-mini-ec) verified the timer on a **2024 Mini**. Windows testing is still needed. Build on x64 Windows with Zig 0.14.1 and `.\Build.ps1`. The EXE and ZIP land in `dist`.

1. Close other hardware utilities. Run the EXE, press **1** to install and approve setup. Upgrading? Uninstall the old version first.
2. Turn on the backlight. Press **Enter** on the built-in keyboard and leave it alone for 32 seconds.
3. Press **Y** only if the light went out after about 30 seconds. Setup checks that the keypress restarted the timer.

Reopen the EXE to toggle (**2**) or uninstall (**1**). After a BIOS change, reinstall to repeat the check. Setup needs internet and leaves [PawnIO](https://pawnio.eu/) installed.

**Other devices are experimental.** Only try this if you've verified an IT5570 on ports `0x4E/0x4F` with timer `0x03E1` and brightness `0x03E2`. Even probing unrelated hardware can change settings or cause damage.

Made by **Dencho**. This Windows service uses StevenRCE0’s timer method and the PawnIO approach from [khant14’s PowerShell script](https://github.com/khant14/gpd-win-mini-ec/blob/main/windows/gpd-kbd-backlight.ps1).
