# Troubleshooting

- **Log file (Windows):** `Documents\ColerEye\ColerEye.log`
- **Cannot save (Windows):** if "Controlled folder access" is on, allow ColerEye to write to Documents.
- **Status shows `Intel/Other` on an NVIDIA/AMD card:** reinstall the GPU driver. On hybrid laptops this is
  normal when the screen is wired to the Intel GPU.
- **No effect in a game:** switch it to borderless windowed mode, and turn off HDR.
- **Color filters conflict (Windows):** turn off Windows Magnifier / Color filters when using the Intel path.
- **Filter looks weaker than set (Windows):** Windows limits gamma ramps. To remove the limit, set the DWORD
  `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM\GdiIcmGammaRange` to 256 and restart.
- **Filter has no effect or is overwritten:** turn off HDR, Night light, f.lux/redshift; use borderless windowed mode.
- **Colors stay changed after a crash:** restarting ColerEye does not restore the gamma; reboot.
- **Linux `no CTM`:** the video driver exposes no `CTM` property. Update Xorg / the driver.
- **Linux + Wayland:** not supported, log in to an X11 session.
