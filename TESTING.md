# Testing MiniGlow

## Without hardware access

Run `Build.ps1` with Zig 0.14.1 on x64 Windows. The native `--test` mode checks all 65,536 pairs of timer and brightness bytes for each of four actions, power-state combinations, a sustained hotkey and a gap in polling. No PawnIO calls occur. `Menu.ps1 -Action Check` additionally verifies the packaged executable, reports service status and checks this machine's SMBIOS and CPU profile.

## On a matching Mini

Close other EC utilities, including the old console prototype. Turn on the keyboard backlight before testing. Use the BAT for every menu operation.

| Test | Expected result |
| --- | --- |
| Install and quit | MiniGlow2025 and PawnIO running, no console stays open |
| Leave keyboard alone for 90 seconds with display awake | Keyboard stays lit at both dim and high settings |
| Hold Ctrl+F12 for 6 seconds, keep holding for another 5 | One toggle only. Stock mode should time out within about 30 seconds after release |
| Release, then repeat | Always-on restored. Check mode with R |
| Turn off keyboard using the hardware shortcut | It stays off in either mode |
| Let Windows turn off the display, then wake with the touchpad | Keyboard goes dark, then returns in always-on mode if firmware permits |
| Close lid on external power with external display connected | Lid close takes priority over the external display |
| Sleep, resume, reboot and log on | Automatic service and helper return, last mode retained |
| Stop, start, update, uninstall twice | No orphan helper or service. PawnIO stays installed |

Watch the actual LEDs. A running service or successful register readback alone does not prove that a light turned on or off. Report BIOS, model, CPU, chosen brightness and the failed step. Keep serial numbers and personal data out of public reports.
