#!/usr/bin/env bash
# Builds the macOS disk image from a staged publish folder.
#
# Usage: New-MacDmg.sh <stage-dir> <version>
set -euo pipefail

if [[ $# -ne 2 ]]; then
    echo "Usage: $0 <stage-dir> <version>" >&2
    exit 2
fi

stage_dir=$1
version=$2

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
out_file="$(pwd)/release_${version}_osx-arm64.dmg"

if [[ ! -f "$stage_dir/FindRomCover" ]]; then
    echo "The staged application was not found in '$stage_dir'." >&2
    exit 1
fi

dmg_root=$(mktemp -d)
trap 'rm -rf "$dmg_root"' EXIT

app="$dmg_root/FindRomCover.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"

cp -R "$stage_dir"/. "$app/Contents/MacOS/"
chmod +x "$app/Contents/MacOS/FindRomCover"

iconset=$(mktemp -d)
trap 'rm -rf "$dmg_root" "$iconset"' EXIT
mkdir -p "$iconset/icon.iconset"

icon_source="$root/FindRomCover/icon/icon.png"
for size in 16 32 128 256 512; do
    sips -z "$size" "$size" "$icon_source" \
        --out "$iconset/icon.iconset/icon_${size}x${size}.png" >/dev/null
    sips -z "$((size * 2))" "$((size * 2))" "$icon_source" \
        --out "$iconset/icon.iconset/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$iconset/icon.iconset" -o "$app/Contents/Resources/icon.icns"

cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key>
    <string>FindRomCover</string>
    <key>CFBundleDisplayName</key>
    <string>FindRomCover</string>
    <key>CFBundleIdentifier</key>
    <string>com.purelogiccode.findromcover</string>
    <key>CFBundleExecutable</key>
    <string>FindRomCover</string>
    <key>CFBundleIconFile</key>
    <string>icon</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>CFBundleShortVersionString</key>
    <string>${version}</string>
    <key>CFBundleVersion</key>
    <string>${version}</string>
    <key>LSMinimumSystemVersion</key>
    <string>11.0</string>
    <key>NSHighResolutionCapable</key>
    <true/>
</dict>
</plist>
PLIST

cp "$root/LICENSE.txt" "$root/README.md" "$root/WhatsNew.md" "$dmg_root/"
ln -s /Applications "$dmg_root/Applications"

hdiutil create -volname "FindRomCover ${version}" -srcfolder "$dmg_root" \
    -ov -format UDZO "$out_file"

ls -l "$out_file"
