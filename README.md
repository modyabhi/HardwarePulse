# Hardware Pulse

A Windows 10/11 hardware dashboard (C# / WinUI 3) with an orange "Overview" gauge layout: CPU and GPU usage dials, memory and disk usage, temperature / clock / fan bars for CPU and GPU, and live network download/upload graphs.

It detects your CPU and graphics card automatically (NVIDIA, AMD or Intel) and shows their names at the bottom of the window.

## What is read, and from where

| Item | Source |
|---|---|
| CPU usage | Windows `GetSystemTimes` |
| CPU temperature, clock, fan | LibreHardwareMonitorLib 0.9.6 (needs admin + sensor driver, see below). Falls back to the Windows ACPI thermal zone if the driver is unavailable. |
| GPU usage, temperature, clock | NVIDIA NVML when an NVIDIA driver is installed, otherwise LibreHardwareMonitorLib (AMD / Intel / NVIDIA) |
| GPU fan | LibreHardwareMonitorLib (RPM), or NVML (percent) |
| Memory | Windows `GlobalMemoryStatusEx` |
| Disk | Windows system drive |
| Network | Windows network adapter byte counters |

## If CPU temperature shows `--`

CPU temperature, clock and fan speed come from a kernel sensor driver, so:

1. **Run as administrator.** The app requests this on launch (UAC prompt).
2. **Install the PawnIO driver** used by current LibreHardwareMonitor releases:
   `winget install namazso.PawnIO`, then restart the app.

The older WinRing0 driver (used by LibreHardwareMonitorLib 0.9.4 and earlier) is blocked by Windows Defender, which is why earlier builds showed no CPU temperature. The line at the bottom of the window tells you which of the above is missing.

## Build on Windows

Requirements for building only: Windows 10/11, .NET 8 SDK (pinned to 8.0.408 in `global.json`), Visual Studio 2022 with the Windows App SDK / Windows 10 SDK components.

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\build.ps1
```

This publishes a self-contained x64 build to `publish\`; run `publish\HardwarePulse.exe`.

Or push the contents of this folder (so `.github` is at the repository root) to GitHub and run the **Build Hardware Pulse for Windows** workflow; it uploads `HardwarePulse-Windows-x64.zip` as an artifact.

## Notes

- Not compiled or hardware-tested in the Linux environment this was written in; a Windows build is required.
- `EnableMsixTooling=true` in the project sends PRI generation through the Windows App SDK NuGet tooling, avoiding the `Microsoft.Build.Packaging.Pri.Tasks.dll` (MSB4062) failure with the .NET CLI.
- The UI is drawn in code on a fixed 890x715 stage inside a `Viewbox`, so it scales with the window.
