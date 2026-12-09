#!/usr/bin/env bash
# Builds the Linux release artifacts (.tar.gz, .deb, .rpm and .AppImage) from a
# staged publish folder. Run from the repository root on the target architecture.
#
# Usage: New-LinuxPackages.sh <stage-dir> <version> <rid> <deb-arch> <nfpm> <appimagetool>
set -euo pipefail

if [[ $# -ne 6 ]]; then
    echo "Usage: $0 <stage-dir> <version> <rid> <deb-arch> <nfpm> <appimagetool>" >&2
    exit 2
fi

stage_dir=$1
version=$2
rid=$3
deb_arch=$4
nfpm=$5
appimagetool=$6

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
out_dir=$(pwd)

if [[ ! -f "$stage_dir/FindRomCover" ]]; then
    echo "The staged application was not found in '$stage_dir'." >&2
    exit 1
fi

app_dir=$(mktemp -d)
nfpm_config=$(mktemp)
appdata_file=$(mktemp)
cleanup() {
    rm -rf "$app_dir" "$nfpm_config" "$appdata_file"
}
trap cleanup EXIT

echo "Creating release_${version}_${rid}.tar.gz"
tar -czf "$out_dir/release_${version}_${rid}.tar.gz" -C "$stage_dir" .

stage_dir=$(cd "$stage_dir" && pwd)
release_date=$(date -u +%Y-%m-%d)
sed -e "s|@VERSION@|$version|g" \
    -e "s|@DATE@|$release_date|g" \
    "$root/installer/linux/com.purelogiccode.FindRomCover.appdata.xml.in" > "$appdata_file"
# mktemp creates 0600; software centers run as the desktop user and must read it.
chmod 0644 "$appdata_file"

sed -e "s|@STAGE_DIR@|$stage_dir|g" \
    -e "s|@REPO_ROOT@|$root|g" \
    -e "s|@APPDATA@|$appdata_file|g" \
    -e "s|@VERSION@|$version|g" \
    -e "s|@DEB_ARCH@|$deb_arch|g" \
    "$root/installer/linux/nfpm.yaml" > "$nfpm_config"

echo "Creating release_${version}_${rid}.deb"
"$nfpm" package --config "$nfpm_config" --packager deb \
    --target "$out_dir/release_${version}_${rid}.deb"

echo "Creating release_${version}_${rid}.rpm"
"$nfpm" package --config "$nfpm_config" --packager rpm \
    --target "$out_dir/release_${version}_${rid}.rpm"

echo "Creating release_${version}_${rid}.AppImage"
mkdir -p "$app_dir/usr/bin" \
    "$app_dir/usr/share/applications" \
    "$app_dir/usr/share/icons/hicolor/256x256/apps" \
    "$app_dir/usr/share/metainfo"

cp -R "$stage_dir"/. "$app_dir/usr/bin/"
cp "$root/installer/linux/com.purelogiccode.FindRomCover.desktop" "$app_dir/com.purelogiccode.FindRomCover.desktop"
cp "$root/installer/linux/com.purelogiccode.FindRomCover.desktop" "$app_dir/usr/share/applications/com.purelogiccode.FindRomCover.desktop"
cp "$root/FindRomCover/icon/icon.png" "$app_dir/findromcover.png"
cp "$root/FindRomCover/icon/icon.png" "$app_dir/usr/share/icons/hicolor/256x256/apps/findromcover.png"
cp "$appdata_file" "$app_dir/usr/share/metainfo/com.purelogiccode.FindRomCover.appdata.xml"
chmod 0644 "$app_dir/usr/share/metainfo/com.purelogiccode.FindRomCover.appdata.xml"

cat > "$app_dir/AppRun" <<'APPRUN'
#!/bin/sh
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/bin/FindRomCover" "$@"
APPRUN

chmod +x "$app_dir/AppRun" "$app_dir/usr/bin/FindRomCover"

# appimagetool refuses AppDirs that are not world-readable (mktemp creates 0700).
chmod -R a+rX "$app_dir"

# CI runners do not provide FUSE; extract-and-run keeps appimagetool usable.
APPIMAGE_EXTRACT_AND_RUN=1 "$appimagetool" "$app_dir" \
    "$out_dir/release_${version}_${rid}.AppImage"

ls -l "$out_dir"/release_"${version}"_"${rid}".*
