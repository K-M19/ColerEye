<p align="center">
    <img src="IMG/B-Theme.png#gh-dark-mode-only" width="420">
    <img src="IMG/W-Theme.png#gh-light-mode-only" width="420">
</p>

ColerEye raises color saturation for chosen games and restores it when you leave them.
It is based on the open-source code of VibranceGUI.

## Support

| | Windows x64 | Linux x64 (X11) |
|---|---|---|
| NVIDIA | NVAPI, per monitor, 100-200 % | `nvidia-settings`, per monitor, 0-200 % |
| AMD | ADL, per monitor | CTM property, per monitor |
| Intel / other | Windows Magnification API, **whole desktop** | CTM property, per monitor (needs a recent Xorg `modesetting` driver) |

Limits: Wayland is not supported. On Intel/other under Windows the effect may not apply to exclusive fullscreen
games and is not visible in screenshots; use borderless windowed mode.

## Windows
Needs the .NET 10 Desktop Runtime (x64). Run `ColerEye_Win_x86_64.exe`.
Settings are in `%APPDATA%\ColerEye`; 1.x settings are imported on first start.

## Linux
Run `ColerEye_Linux_x86_64.AppImage` (`chmod +x` first). The window lets you add games and set their level.
The .NET 10 runtime is inside. Needs an X11 session with GTK 3; the NVIDIA driver also needs `nvidia-settings`.
Closing the window quits and restores the colors, so minimize it to keep it running.
If something is wrong, the status line says why; `./ColerEye_Linux_x86_64.AppImage doctor` prints details.

## Build
On Windows run `build.bat`. It needs the .NET 10 SDK, plus WSL for the AppImage.

    publish\win-x64\ColerEye_Win_x86_64.exe
    publish\ColerEye_Linux_x86_64.AppImage

On Linux run `./build-linux.sh` (needs the .NET 10 SDK, curl, file).

## Version
Edit `Version.txt` (for example `2.2.0`), then build. Windows and Linux both take their version from it;
do not add `<Version>` to a `.csproj`.
