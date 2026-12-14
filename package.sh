#!/bin/sh
# Builds Moflex Studio for Windows, macOS (Apple Silicon + Intel) and Linux into dist/, from the current
# commit (the backend in app/ is taken with git archive, so only committed files ship):
#   Moflex.Studio.zip                  Windows: "Moflex Studio/Moflex Studio.exe" + app/
#   Moflex.Studio-macos-arm64.zip      "Moflex Studio.app" (backend in Contents/MacOS/app)
#   Moflex.Studio-macos-x64.zip
#   Moflex.Studio-x86_64.AppImage      Linux (backend in usr/bin/app)
# Needs: the .NET 10 SDK (~/.dotnet), mksquashfs (brew install squashfs), iconutil (macOS).
#   ./package.sh            (the version is AppVersion in gui/)
set -e
cd "$(dirname "$0")"
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1
VER=$(sed -n 's/.*const string AppVersion = "\([^"]*\)".*/\1/p' gui/*.cs | head -1)
[ -n "$VER" ] || { echo "no AppVersion in gui/"; exit 1; }
# OUT / WORK: where the packages and the build files go (default dist/ and .cache/pkg; both get big)
OUT=${OUT:-dist}; WORK=${WORK:-.cache/pkg}
rm -rf "$OUT" "$WORK"; mkdir -p "$OUT" "$WORK"
OUT=$(cd "$OUT" && pwd); WORK=$(cd "$WORK" && pwd)

# the backend, as committed
git archive --format=tar HEAD app moflex-studio.cmd README.md | (mkdir -p "$WORK/src" && tar -x -C "$WORK/src")

pub() {   # pub RID -> $WORK/pub-RID (self-contained; one file on Windows)
    extra=""
    [ "$1" = win-x64 ] && extra="-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true"
    dotnet publish gui/MoflexStudio.csproj -c Release -r "$1" --self-contained true -p:DebugType=none $extra -o "$WORK/pub-$1" >/dev/null
}

# ---- Windows
pub win-x64
W="$WORK/win/Moflex Studio"; mkdir -p "$W"
cp "$WORK/pub-win-x64/Moflex Studio.exe" "$W/"
cp -R "$WORK/src/app" "$WORK/src/moflex-studio.cmd" "$WORK/src/README.md" "$W/"
(cd "$WORK/win" && zip -q -r -X "$OUT/Moflex.Studio.zip" "Moflex Studio")

# ---- icons: the clown, from the Windows .ico
mkdir -p "$WORK/icon.iconset"
sips -s format png src/icon.ico --out "$WORK/icon.png" >/dev/null
for s in 16 32 128 256 512; do
    sips -z $s $s "$WORK/icon.png" --out "$WORK/icon.iconset/icon_${s}x${s}.png" >/dev/null
    sips -z $((s * 2)) $((s * 2)) "$WORK/icon.png" --out "$WORK/icon.iconset/icon_${s}x${s}@2x.png" >/dev/null
done
iconutil -c icns "$WORK/icon.iconset" -o "$WORK/icon.icns"

# ---- macOS: one .app per architecture
for a in arm64 x64; do
    pub osx-$a
    A="$WORK/mac-$a/Moflex Studio.app"; mkdir -p "$A/Contents/MacOS" "$A/Contents/Resources"
    cp -R "$WORK/pub-osx-$a/." "$A/Contents/MacOS/"
    cp -R "$WORK/src/app" "$A/Contents/MacOS/"
    cp "$WORK/icon.icns" "$A/Contents/Resources/icon.icns"
    cat > "$A/Contents/Info.plist" <<PL
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>Moflex Studio</string>
  <key>CFBundleDisplayName</key><string>Moflex Studio</string>
  <key>CFBundleIdentifier</key><string>com.clownsec.moflexstudio</string>
  <key>CFBundleVersion</key><string>$VER</string>
  <key>CFBundleShortVersionString</key><string>$VER</string>
  <key>CFBundleExecutable</key><string>Moflex Studio</string>
  <key>CFBundleIconFile</key><string>icon.icns</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
PL
    codesign --force --deep -s - "$A" 2>/dev/null || true      # ad-hoc: Apple Silicon won't run unsigned code
    (cd "$WORK/mac-$a" && ditto -c -k --keepParent "Moflex Studio.app" "$OUT/Moflex.Studio-macos-$a.zip")
done

# ---- Linux AppImage (the AppImage runtime + a squashfs of the app), as Big Top's
pub linux-x64
RT=.cache/runtime-x86_64; mkdir -p .cache
[ -s "$RT" ] || curl -fsSL -o "$RT" https://github.com/AppImage/type2-runtime/releases/download/continuous/runtime-x86_64
AD="$WORK/AppDir"; mkdir -p "$AD/usr/bin"
cp -R "$WORK/pub-linux-x64/." "$AD/usr/bin/"
cp -R "$WORK/src/app" "$AD/usr/bin/"
cat > "$AD/AppRun" <<'RUN'
#!/bin/sh
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/bin/Moflex Studio" "$@"
RUN
chmod +x "$AD/AppRun"
sips -z 256 256 "$WORK/icon.png" --out "$AD/moflex-studio.png" >/dev/null
ln -s moflex-studio.png "$AD/.DirIcon"
cat > "$AD/moflex-studio.desktop" <<DESK
[Desktop Entry]
Type=Application
Name=Moflex Studio
Comment=Make moflex videos and CIAs for the 3DS
Exec=moflex-studio
Icon=moflex-studio
Categories=AudioVideo;Video;
Terminal=false
X-AppImage-Version=$VER
DESK
# everything readable and runnable by every user: a drive without Unix permissions (exFAT) leaves the
# copied files owner-only, and in the AppImage they'd belong to root
mksquashfs "$AD" "$WORK/app.squashfs" -root-owned -noappend -comp gzip -quiet -action 'chmod(755)@true'
cat "$RT" "$WORK/app.squashfs" > "$OUT/Moflex.Studio-x86_64.AppImage"
chmod +x "$OUT/Moflex.Studio-x86_64.AppImage"

echo "built $VER:"; ls -la "$OUT"
