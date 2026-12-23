#!/usr/bin/env bash
# Builds publish/ColerEye_Linux_x86_64.AppImage (needs the .NET 10 SDK, curl, file).
# The .NET 10 runtime is bundled, so the target machine needs no .NET install.
set -euo pipefail
cd "$(dirname "$0")"

APPDIR=publish/AppDir
rm -rf "$APPDIR"
mkdir -p "$APPDIR/usr/bin"
dotnet publish src/linux/ColerEye.Linux.csproj -c Release -r linux-x64 --self-contained true -o "$APPDIR/usr/bin"
cp packaging/linux/coloreye.png "$APPDIR/usr/bin/"   # window icon
cp packaging/linux/AppRun "$APPDIR/AppRun"
cp packaging/linux/coloreye.desktop packaging/linux/coloreye.png "$APPDIR/"
chmod +x "$APPDIR/AppRun" "$APPDIR/usr/bin/ColerEye"

TOOL=tools/appimagetool-x86_64.AppImage
if [ ! -x "$TOOL" ]; then
  mkdir -p tools
  curl -fL -o "$TOOL.part" https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage
  chmod +x "$TOOL.part"
  mv "$TOOL.part" "$TOOL"
fi
ARCH=x86_64 "$TOOL" --appimage-extract-and-run "$APPDIR" publish/ColerEye_Linux_x86_64.AppImage
rm -rf "$APPDIR"
echo "Built publish/ColerEye_Linux_x86_64.AppImage"
