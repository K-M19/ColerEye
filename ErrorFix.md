# Troubleshooting

- **Log file (Windows):** `%APPDATA%\ColerEye\ColerEye.log`
- **Status shows `Intel/Other` on an NVIDIA/AMD card:** reinstall the GPU driver. On hybrid laptops this is
  normal when the screen is wired to the Intel GPU.
- **No effect in a game:** switch it to borderless windowed mode, and turn off HDR.
- **Color filters conflict (Windows):** turn off Windows Magnifier / Color filters when using the Intel path.
- **Linux `no CTM`:** the video driver exposes no `CTM` property. Update Xorg / the driver.
- **Linux + Wayland:** not supported, log in to an X11 session.
