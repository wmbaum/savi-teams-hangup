# Savi Teams Hang-up

A Windows system tray app that lets you leave a Microsoft Teams meeting by pressing the Call button on a Plantronics Savi 7xx headset. The button still works when another window is in front of Teams, so you can leave the meeting while away from your desk.

## Requirements

- Plantronics Savi 7xx USB base with hardware ID `VID_047F&PID_AC01`. Connect the base to the PC by USB and select the computer line on the base.
- Microsoft Teams desktop app in your signed-in, unlocked Windows session. Teams must use its default Windows hang-up shortcut, **Ctrl+Shift+H**. [Teams keyboard shortcuts](https://support.microsoft.com/en-us/accessibility/teams/keyboard-shortcuts-for-microsoft-teams)
- For the build below, use 64-bit Windows with the .NET Framework 4.x C# compiler at the indicated path. The source uses the standard framework libraries and Windows APIs.

The headset button was tested in a solo Teams desktop meeting with Teams in the background at the time of the press. Other Savi hardware IDs and Teams in a browser are unverified.

## Build

Run these commands in PowerShell from the repository directory.

```powershell
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw "The .NET Framework C# compiler was not found at $compiler."
}

New-Item -ItemType Directory -Path .\build -Force | Out-Null
& $compiler /nologo /target:winexe /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /win32icon:SaviTeamsHangup.ico /resource:SaviTeamsHangup.ico /out:build\SaviTeamsHangup.exe SaviTeamsHangup.cs
if ($LASTEXITCODE -ne 0) {
    throw "The build failed with exit code $LASTEXITCODE."
}
```

The build produces `build\SaviTeamsHangup.exe`. Exit any running copy of that executable before rebuilding over it.

## Run and test

1. Start the helper with `.\build\SaviTeamsHangup.exe`. Look for the headset with a red × badge in the system tray near the clock or in the hidden icons menu. To run it for two minutes, use `.\build\SaviTeamsHangup.exe 120`.
2. In the Teams desktop app, start a solo meeting from **Calendar → Meet now** and select the Savi as your microphone and speaker.
3. Switch to another window and briefly press **Call** on the headset. Verify that Teams leaves the meeting. [Start an instant Teams meeting](https://support.microsoft.com/en-us/teams/meetings/start-an-instant-meeting-in-microsoft-teams)

Right-click the tray icon to see the latest headset action or select **Exit**. Only one copy runs per Windows session.

## Start when you sign in

Keep the executable in a stable location. Press **Win+R**, enter `shell:startup`, and create a shortcut to `SaviTeamsHangup.exe` in that folder. Windows starts the helper in the tray at your next sign-in. To disable automatic startup, remove the shortcut from that folder. [Windows startup apps](https://support.microsoft.com/en-us/windows/experience/startup-boot/configure-startup-applications-in-windows)

## How it works

The helper listens for Windows Raw Input from the Savi base’s vendor-defined HID collection. It identifies a Call press by report ID `0x04` and bit `0x10` in the next byte. It suppresses repeat reports within one second.

When the helper finds exactly one visible Teams desktop window with a meeting video pane, it brings that window to the foreground, confirms it has focus, then sends **Ctrl+Shift+H**. The tray menu shows the result of the most recent Call press. The helper handles USB input and the Teams shortcut locally.

## Troubleshooting

- **The headset drops audio but Teams stays joined.** Check that the helper is running, the base is on the computer line, and the meeting is open in the desktop app. Right-click the tray icon to see whether it recognized the press.
- **The tray menu says Windows kept Teams in the background.** Run Teams and the helper in the ordinary unlocked Windows desktop session. Windows can block activation from a sandbox or from a different privilege level.
- **The helper sends the shortcut but Teams stays joined.** Check **Keyboard shortcuts** in Teams for the default **Ctrl+Shift+H** binding and check the meeting window for a confirmation prompt.
- **Windows Security shows a notice.** The locally built executable is unsigned. During testing, Defender recorded a sample upload for analysis. Check the specific notice in **Windows Security → Protection history** and follow your organization’s guidance if it reports a block or detection. [Microsoft Protection History](https://support.microsoft.com/en-us/windows/security/windows-security/protection-history-in-the-windows-security-app)
