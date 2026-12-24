<p align="center">
    <img src="IMG/B-Theme.png#gh-dark-mode-only" width="420">
    <img src="IMG/W-Theme.png#gh-light-mode-only" width="420">
</p>

<div align="center">

[![License][shield-repo-license]][repo-license]
[![Version][shield-repo-latest]][repo-latest]


</div>

[shield-repo-license]:  https://img.shields.io/github/license/K-M19/ColerEye
[shield-repo-latest]:   https://img.shields.io/github/v/release/K-M19/ColerEye

[repo-license]:  https://github.com/K-M19/ColerEye/blob/main/LICENSE
[repo-latest]:   https://github.com/K-M19/ColerEye/releases/latest

**ColerEye** is a tool for adjusting color vibrance (**Digital Vibrance**), color saturation (**Saturation**), and other color-related settings for **NVIDIA, AMD, and Intel** GPUs.

Supports both dedicated GPUs (dGPUs) and integrated GPUs (iGPUs), with compatibility for **Linux and Windows x64** operating systems.

It is based on the open-source code of VibranceGUI.

## Download
- [Download ColorEye](https://github.com/K-M19/ColerEye/releases/latest)

## Support
| | Windows x64 | Linux x64 (X11) |
|---|---|---|
| NVIDIA | NVAPI, per monitor, 100-200 % | `nvidia-settings`, per monitor, 0-200 % |
| AMD | ADL, per monitor | CTM property, per monitor |
| Intel / other | Windows Magnification API, **whole desktop** | CTM property, per monitor (needs a recent Xorg `modesetting` driver) |

Limits: Wayland is not supported. On Intel/other under Windows the effect may not apply to exclusive fullscreen
games and is not visible in screenshots; use borderless windowed mode.


## Linux
Run `ColerEye_Linux_x86_64.AppImage` (`chmod +x` first). The window lets you add games and set their level.
The .NET 10 runtime is inside. Needs an X11 session with GTK 3; the NVIDIA driver also needs `nvidia-settings`.
Closing the window quits and restores the colors, so minimize it to keep it running.
If something is wrong, the status line says why; `./ColerEye_Linux_x86_64.AppImage doctor` prints details.
