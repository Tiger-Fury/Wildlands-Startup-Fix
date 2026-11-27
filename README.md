# Ghost Recon Wildlands Startup Fix

A standalone Windows launcher by **Tiger Fury** for the long splash-screen delay in **Tom Clancy's Ghost Recon Wildlands**.

Temporarily applies Windows Efficiency Mode during startup, then restores the game's original CPU power scheduling and process priority. No Python or PowerShell is needed to run it.

## Download

**[Download Wildlands Startup Fix v1.0.0](https://github.com/Tiger-Fury/Wildlands-Startup-Fix/releases/download/v1.0.0/Wildlands-Startup-Fix-v1.0.0.zip)**

[Release notes and assets](https://github.com/Tiger-Fury/Wildlands-Startup-Fix/releases/tag/v1.0.0) · [SHA-256 checksum](https://github.com/Tiger-Fury/Wildlands-Startup-Fix/releases/download/v1.0.0/SHA256SUMS.txt)

The ZIP includes the executable, optional desktop shortcut installer, C# source, build script, and these instructions. Extract the ZIP before running anything.

## Requirements

- 64-bit Windows 11. This workaround was tested on an Intel Core i9-14900KF system.
- .NET Framework 4.x.
- Ubisoft Connect, signed in with access to Wildlands.
- The current version expects the game executable at this location:

  ```text
  C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Tom Clancy's Ghost Recon Wildlands\GRW.exe
  ```

If your game is installed elsewhere, change the `GamePath` constant near the top of `Wildlands-Startup-Fix.cs` to the full path to your `GRW.exe`, then rebuild. Other locations and Steam installations have not been validated with this version.

## How to use

1. Extract the download into a permanent folder you can write to.
2. Close Wildlands if it is already running.
3. Double-click **Wildlands-Startup-Fix.exe** and accept the Windows administrator prompt.
4. The launcher starts the game through Ubisoft Connect and handles the temporary startup settings automatically.

For a desktop shortcut, double-click **Install-Shortcut.cmd**. This creates **Wildlands - Fast Start**, pointing directly to the executable. Keep the extracted folder in place after installing the shortcut.

Use this launcher each time you want the workaround. Opening the game normally does not apply it.

## What it does

1. Requests administrator access so it can adjust the game process.
2. Launches Wildlands through `uplay://launch/1771/0`.
3. Waits for the game process, then allows 12 seconds for the initial launcher handoff.
4. Saves the game's original CPU power scheduling and process priority.
5. Enables the execution-speed power-throttling setting used for Efficiency Mode and changes the process priority to **Below Normal** for **60 seconds**.
6. Restores the saved settings and exits. If the process exits during the startup period, the helper briefly checks for a replacement game process.

The 60-second period is a timer, **not menu detection**. The helper does not stay running during gameplay after completing restoration. It does not edit game files, saves, CPU affinity, BIOS settings, or Windows security settings.

## Results and limitations

During testing on the author's i9-14900KF system, the game went from a prolonged splash-screen delay to reaching the menu quickly. This is a workaround that helped that setup, not a guaranteed solution for every loading problem.

DXVK and an Aurora Vulkan overlay were present during investigation. The successful native DirectX test used the game without those DXVK files, and the Aurora Vulkan layer was not loaded. **This launcher does not remove mods, DXVK, trainers, or overlays.**

Do not forcibly terminate the helper during its 60-second startup period. Its normal completion and handled-error paths attempt to restore the saved settings. If the helper is forcibly stopped, close Wildlands to reset the process settings before relaunching.

## Build from source

The launcher is written in **C#** and uses Windows APIs through P/Invoke. It builds as an **x64 .NET Framework Windows executable**. It has no NuGet dependencies.

### Build script

Download the repository source and extract it, then double-click **Build.cmd**, or run it from Command Prompt in the source folder:

```bat
Build.cmd
```

The script uses the 64-bit .NET Framework compiler at:

```text
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
```

The output is **Wildlands-Startup-Fix.exe**, beside the source file. A successful build prints the output path; a failed build returns a nonzero exit code. Running the compiler does not require changing PowerShell's execution policy.

### Manual build in Command Prompt

From the directory containing `Wildlands-Startup-Fix.cs`, run:

```bat
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /reference:System.Windows.Forms.dll /out:Wildlands-Startup-Fix.exe Wildlands-Startup-Fix.cs
```

`/target:winexe` prevents a console window from opening. `/platform:x64` targets 64-bit Windows. The Windows Forms reference supplies the error dialogs; the launcher has no main application window.

### Visual Studio

If the Framework compiler is unavailable, install Visual Studio's **.NET desktop development** components and a .NET Framework targeting pack. Create a **Windows Forms App (.NET Framework)** project, remove the generated form and startup files, add `Wildlands-Startup-Fix.cs`, select **x64**, and build **Release**. The supplied source already includes the application's `Main` method.

### Self-test

From Command Prompt:

```bat
start /wait "" Wildlands-Startup-Fix.exe --self-test
echo %ERRORLEVEL%
```

This tests reading, applying, and restoring scheduling on the **helper's own process**. It does not launch Wildlands and does not prove that a particular game's splash-screen delay is resolved. A zero exit code indicates success; details are appended to `Wildlands-Startup-Fix.log`.

## Troubleshooting and removal

- **The game is already running:** close it, then launch using the shortcut.
- **The game is not found:** check the required installation path above and Ubisoft Connect sign-in.
- **An error appears:** read `Wildlands-Startup-Fix.log` beside the executable.
- **The delay remains:** the fixed startup duration may not suit your system, or the cause may differ. This launcher is not a universal repair tool.
- **To stop using the fix:** close the game and helper, then launch Wildlands normally. Delete the shortcut and extracted folder if no longer needed. No system settings need to be undone.

## Credits

Created by **Tiger Fury**. Ghost Recon Wildlands and Ubisoft Connect belong to their respective owners. This is an unofficial community workaround and is not affiliated with Ubisoft.
