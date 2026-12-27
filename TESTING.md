# Testing MiniGlow

## Without hardware access

Run `Build.ps1` with Zig 0.14.1 on x64 Windows. The native `--test` mode checks all 65,536 pairs of timer and brightness bytes for each of four actions, power-state combinations and simulated EC operations. No PawnIO calls occur. `Menu.ps1 -Action Check` additionally verifies the packaged executable, reports service status and checks this machine's SMBIOS and CPU profile.

## On a matching Mini

Close other EC utilities, including the old console prototype. Turn on the keyboard backlight before testing. Use the BAT for every menu operation.

| Test | Expected result |
| --- | --- |
| Install and quit | MiniGlow2025 and PawnIO running, no console stays open |
| Leave keyboard alone for 90 seconds with display awake | Keyboard stays lit at both dim and high settings |
| Choose 2, then Q and wait without typing | Stock mode times out after approximately 30 seconds from the last physical keypress |
| Choose 2 again, then Q | Always-on resumes without flashing |
| Update from 0.1.x | One MiniGlowService process in Session 0. No MiniGlow2025 Run entry |
| Turn off keyboard using the hardware shortcut | It stays off in either mode |
| Let Windows turn off the display, then wake with the touchpad | Keyboard goes dark, then returns in always-on mode if firmware permits |
| Close lid on external power with external display connected | Lid close takes priority over the external display |
| Sleep, resume, reboot and log on | Automatic service returns, last mode retained |
| Stop, start, update, uninstall twice | No orphan service. PawnIO stays installed |

Watch the actual LEDs. A running service or successful register readback alone does not prove that a light turned on or off. Report BIOS, model, CPU, chosen brightness and the failed step. Keep serial numbers and personal data out of public reports.
