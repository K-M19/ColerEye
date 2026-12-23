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

ColerEye raises color saturation for chosen games and restores it when you leave them.
It is based on the open-source code of VibranceGUI.

## Color filter
Each app has two modes: **Saturation only**, or **Color filter** (NVIDIA Freestyle style): exposure, contrast,
highlights, shadows, gamma, black/white point, temperature, tint, saturation, and the effects black & white,
sepia and color-blind assist. Nothing is injected into the game. Sharpen, clarity, vignette, film grain and
other ReShade effects that read neighbouring pixels are not possible this way.

| Filter part | Windows | Linux (X11) |
|---|---|---|
| Tone sliders, temperature, tint | per monitor (gamma ramp) | per monitor (gamma table) |
| Effects | **whole desktop** | per monitor, needs CTM (not on the NVIDIA driver) |
| Saturation below 100 % on NVIDIA | **whole desktop** | per monitor |

## Profiles
A profile stores the mode, saturation level and filter of an app under a name you choose, in
`Documents/ColerEye/profile/<name>.colereye`. Profiles can be imported and exported, and work on both
Windows and Linux. The resolution setting is not part of a profile. On Linux the settings file is
`Documents/ColerEye/config`.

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

## Windows
Needs the .NET 10 Desktop Runtime (x64). Run `ColerEye_Win_x86_64.exe`.
Settings are in `Documents\ColerEye`; files from `%APPDATA%\ColerEye` are moved there on first start.

## Linux
Run `ColerEye_Linux_x86_64.AppImage` (`chmod +x` first). The window lets you add games and set their level.
The .NET 10 runtime is inside. Needs an X11 session with GTK 3; the NVIDIA driver also needs `nvidia-settings`.
Closing the window quits and restores the colors, so minimize it to keep it running.
If something is wrong, the status line says why; `./ColerEye_Linux_x86_64.AppImage doctor` prints details.