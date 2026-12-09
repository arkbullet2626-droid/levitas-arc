# Levitas Arc

A free, open-source Windows 10/11 display colour tool by Opifex Studios.

Levitas Arc changes what your screen shows: saturation, brightness, contrast, warmth, gamma,
NVIDIA Digital Vibrance, resolution and refresh rate. It never reads or writes game memory and
never injects into a game. No account, no licence key, no telemetry.

## Status

Phase 1 spike: a console tool that proves each Windows call works on real hardware before the
WinUI 3 app is built.

| Area | How | Survives a crash? |
| --- | --- | --- |
| Colour filter | Windows Magnification API (full-screen colour matrix) | No, Windows clears it when the app exits |
| Gamma | Per-monitor gamma ramp | Yes, so the original is saved and restored |
| NVIDIA vibrance | NVAPI, from the NVIDIA driver | Yes, so the original is saved and restored |
| Resolution | Windows display settings, temporary changes only | Reverts on reset or reboot |

## Download

Get `levitas-arc-spike-<version>-win-x64.zip` from the Releases page, unzip it, and double-click
`levitas-spike.exe`. A menu opens; choose 1 for the guided test, which saves
`levitas-test-report.txt` on your desktop. Nothing to install: the .NET runtime is inside the exe.
It is not signed yet, so Windows SmartScreen will warn: choose More info, then Run anyway.

To publish a new download, run the release workflow from the Actions tab with a version such as `v0.1.0` (or push that tag). It builds the zip and attaches it to a Release.

## Try the spike from source

Requires the .NET 8 SDK on Windows.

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
dotnet build LevitasArc.sln
dotnet test LevitasArc.sln
```

## Fair play

Some optional features planned for later (Dark Boost, zoom, crosshair overlay) are off by default,
because some games' rules ban them. Check the rules of the games you play.

## Credits

NVAPI function IDs come from NVIDIA's public [NVAPI SDK](https://github.com/NVIDIA/nvapi).

## License

MIT. See [LICENSE](LICENSE).
