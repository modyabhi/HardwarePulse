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

## Automated Windows build (no local development setup)

This project includes a GitHub Actions workflow at `.github/workflows/build-windows.yml`.

1. Create a new GitHub repository and upload the contents of this project.
2. Open the repository's **Actions** tab.
3. Select **Build Hardware Pulse for Windows** and choose **Run workflow** (or push to `main` / `master`).
4. When the run completes, open the run and download the `HardwarePulse-Windows-x64` artifact.

The downloaded ZIP contains the published application. Extract it and run `HardwarePulse.exe`. This workflow builds the app on a Windows runner; it does not mean the binary has already been built or tested.
