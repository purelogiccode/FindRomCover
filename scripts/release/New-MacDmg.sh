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

work_dir=$(mktemp -d)
dmg_root="$work_dir/dmg"
app="$dmg_root/FindRomCover.app"
iconset="$work_dir/icon.iconset"
rw_image="$work_dir/FindRomCover-rw.dmg"
mount_point="$work_dir/mount"

cleanup() {
    hdiutil detach "$mount_point" -quiet 2>/dev/null || true
    rm -rf "$work_dir"
}
trap cleanup EXIT

mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources" "$iconset"
cp -R "$stage_dir"/. "$app/Contents/MacOS/"
chmod +x "$app/Contents/MacOS/FindRomCover"

icon_source="$root/FindRomCover/icon/icon.png"
for size in 16 32 128 256 512; do
    sips -z "$size" "$size" "$icon_source" \
        --out "$iconset/icon_${size}x${size}.png" >/dev/null
    sips -z "$((size * 2))" "$((size * 2))" "$icon_source" \
        --out "$iconset/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$iconset" -o "$app/Contents/Resources/icon.icns"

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

# hdiutil's automatic sizing can underestimate the image, so create a generous
# read-write image, populate it, then convert it to the compressed distribution.
size_mb=$(($(du -sk "$dmg_root" | cut -f1) / 1024 + 128))
mkdir -p "$mount_point"
hdiutil create -size "${size_mb}m" -fs HFS+ -volname "FindRomCover ${version}" -ov "$rw_image"
hdiutil attach "$rw_image" -nobrowse -readwrite -mountpoint "$mount_point"
cp -R "$dmg_root"/. "$mount_point"/
sync
hdiutil detach "$mount_point" -quiet
hdiutil convert "$rw_image" -format UDZO -ov -o "$out_file"

ls -l "$out_file"
