# Hardware Pulse

A Windows 10/11 desktop hardware dashboard built with C# and WinUI 3. It features large circular CPU/GPU temperature gauges, matching utilisation gauges, and rolling utilisation/temperature graphs.

## Telemetry

- CPU utilisation: Windows `GetSystemTimes`.
- CPU temperature and clock: LibreHardwareMonitor sensor interface.
- NVIDIA GPU utilisation, temperature, VRAM, power, fan and graphics clock: NVIDIA Management Library (NVML), loaded from the installed NVIDIA driver when available.
- If NVML is unavailable, GPU temperature/utilisation fall back to sensors exposed by LibreHardwareMonitor. VRAM, power, fan and clock may remain unavailable in fallback mode.

Sensor availability depends on the hardware, driver and permissions. Some motherboard/CPU temperature sensors may require running the app as Administrator. The app does not force elevation.

## Build on Windows

Requirements for building only: Windows 10/11, .NET 8 SDK, and Visual Studio 2022 with the Windows App SDK / Windows 10 SDK components. These are development requirements; the published app is configured for self-contained deployment.

1. Extract this folder.
2. Open PowerShell in the project folder.
3. Run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\build.ps1
```

The script publishes an x64 self-contained, unpackaged build to `publish\`. It includes the .NET runtime and Windows App SDK runtime components. The NVIDIA driver is still required for NVML telemetry; it is not bundled with the app.

## Notes

- This source project has not been compiled or hardware-tested in this Linux environment.
- The project targets Windows x64. A Windows build machine is required to produce and validate the `.exe`.
- NVML is loaded dynamically from `nvml.dll`; NVIDIA driver installations differ in where they expose this library. If it cannot be loaded, the app uses LibreHardwareMonitor's available GPU sensors.


## Build toolchain pin

This project pins the .NET SDK to 8.0.408 in `global.json`. The GitHub Actions workflow uses `windows-2022`, verifies the selected SDK, clears stale build outputs/NuGet caches, restores and publishes for `win-x64`, and checks that `HardwarePulse.exe` exists before uploading the artifact.


## Windows App SDK PRI tooling workaround

The project explicitly enables `EnableMsixTooling=true`. This directs PRI generation through the Windows App SDK NuGet-provided tooling rather than attempting to load `Microsoft.Build.Packaging.Pri.Tasks.dll` from the .NET SDK directory. This addresses the `ExpandPriContent` MSB4062 failure seen in the GitHub Actions build.
