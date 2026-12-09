# Levitas Arc

A free, open-source Windows 10/11 display colour tool by Opifex Studios.

Levitas Arc changes what your screen shows: saturation, brightness, contrast, warmth, gamma,
NVIDIA Digital Vibrance, resolution and refresh rate. It never reads or writes game memory and
never injects into a game. No account, no licence key, no telemetry.

## What's in it

- **Colour:** a whole-screen filter for saturation, brightness, contrast and warmth.
- **Per monitor:** NVIDIA Digital Vibrance and gamma, defaulting to your main monitor.
- **Display:** resolution and refresh rate, tried first and kept only if you say so.
- **Game profiles:** give a game its own look; it switches on when the game is in front and back when you leave it.
- **Presets and scenes:** built-in and your own presets. Show one as a scene while you play (Ctrl+Alt+F10 steps through them), copy it into a game's look, or share it as a short code.
- **Hotkeys:** pause colours, next scene and open the app, all changeable in Settings.
- **Tray and start with Windows:** closing the window keeps Levitas Arc in the tray so profiles keep working. Quit from the tray menu.
- **Safe to quit:** quitting puts gamma and vibrance back; the colour filter clears with it.

| Area | How | Survives a crash? |
| --- | --- | --- |
| Colour filter | Windows Magnification API (full-screen colour matrix) | No, Windows clears it when the app exits |
| Gamma | Per-monitor gamma ramp | Yes, so the original is saved and restored on next start |
| NVIDIA vibrance | NVAPI, from the NVIDIA driver | Yes, so the original is saved and restored on next start |
| Resolution | Windows display settings | Kept only when you choose Keep |

## Download

Get `LevitasArc-<version>-win-x64.zip` from the Releases page, unzip it anywhere, and double-click
`LevitasArc.exe`. Nothing to install.

The `levitas-arc-spike` zip is a command-line test tool: double-click it for a guided test that
saves `levitas-test-report.txt` on your desktop.
It is not signed yet, so Windows SmartScreen will warn: choose More info, then Run anyway.

To publish a new download, run the release workflow from the Actions tab with a version such as `v0.1.0` (or push that tag). It builds the zip and attaches it to a Release.

## Try the spike from source

Requires the .NET 10 SDK on Windows. The app (`src/LevitasArc.App`) builds on Windows only.

```
dotnet run --project src/LevitasArc.Spike -- info
dotnet run --project src/LevitasArc.Spike -- color 150
dotnet run --project src/LevitasArc.Spike -- vibrance 70
dotnet run --project src/LevitasArc.Spike -- reset
```

Run with no arguments for every command. `reset` puts gamma and vibrance back to how they were
before the first change.

## Build and test

```
dotnet test tests/LevitasArc.Core.Tests
dotnet run --project src/LevitasArc.App -p:Platform=x64
```

## Fair play

Some optional features planned for later (Dark Boost, zoom, crosshair overlay) are off by default,
because some games' rules ban them. Check the rules of the games you play.

## Credits

NVAPI function IDs come from NVIDIA's public [NVAPI SDK](https://github.com/NVIDIA/nvapi).

## License

MIT. See [LICENSE](LICENSE).
