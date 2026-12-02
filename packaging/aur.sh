#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."

USAGE="usage: packaging/aur.sh <version> <build> <x64 AppImage> <arm64 AppImage>   (AUR=<a clone of the AUR repository> writes the package there; PUSH=1 also commits and pushes it)"
VERSION="${1:?$USAGE}"
BUILD="${2:?$USAGE}"
X64="${3:?$USAGE}"
ARM="${4:?$USAGE}"
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "The version is like 1.0.0" >&2; exit 1; }
[[ "$BUILD" =~ ^[0-9]+$ ]] || { echo "The build is a whole number" >&2; exit 1; }
[ -f "$X64" ] || { echo "No AppImage $X64" >&2; exit 1; }
[ -f "$ARM" ] || { echo "No AppImage $ARM" >&2; exit 1; }

NAME=digisensus-recorder-bin
RELEASE=1
DESCRIPTION="Call recorder with transcripts and AI meeting notes, with no bot joining the call"
SITE=https://digisensus.com/call-recorder-mac/
DOWNLOADS=https://github.com/Digisensus/digisensus-recorder-linux/releases/download
DEPENDS=(ca-certificates fontconfig gcc-libs glibc hicolor-icon-theme libice libpulse libsm libx11 libxcursor libxext libxi libxrandr openssl)
OPTIONAL=(
    "gnome-keyring: keeps the sign-in and API keys in the keyring"
    "gnome-shell-extension-appindicator: the tray icon on GNOME"
)
OUT="${AUR:-dist/aur}"
mkdir -p "$OUT"

sha256() {
    if command -v sha256sum >/dev/null; then sha256sum "$1" | cut -d' ' -f1; else shasum -a 256 "$1" | cut -d' ' -f1; fi
}

quoted() {
    local item
    for item in "$@"; do printf "'%s' " "$item"; done | sed 's/ $//'
}

listed() {
    local key="$1" item
    shift
    for item in "$@"; do printf '\t%s = %s\n' "$key" "$item"; done
}

X64_SUM="$(sha256 "$X64")"
ARM_SUM="$(sha256 "$ARM")"

cat > "$OUT/PKGBUILD" <<PKGBUILD
# Maintainer: Digisensus <info@digisensus.com>

pkgname=$NAME
pkgver=$VERSION
pkgrel=$RELEASE
_build=$BUILD
pkgdesc="$DESCRIPTION"
arch=('x86_64' 'aarch64')
url="$SITE"
license=('GPL-3.0-only')
depends=($(quoted "${DEPENDS[@]}"))
makedepends=('squashfs-tools')
optdepends=($(quoted "${OPTIONAL[@]}"))
provides=('digisensus-recorder')
conflicts=('digisensus-recorder')
options=('!strip' '!debug')
source_x86_64=("digisensus-recorder-\$pkgver-\$_build-x64.AppImage::$DOWNLOADS/v\$pkgver/Digisensus-Recorder-\$pkgver-\$_build-x86_64.AppImage")
source_aarch64=("digisensus-recorder-\$pkgver-\$_build-arm64.AppImage::$DOWNLOADS/v\$pkgver/Digisensus-Recorder-\$pkgver-\$_build-aarch64.AppImage")
sha256sums_x86_64=('$X64_SUM')
sha256sums_aarch64=('$ARM_SUM')

prepare() {
  cd "\$srcdir"
  local image offset
  image="\$(echo digisensus-recorder-\$pkgver-\$_build-*.AppImage)"
  offset="\$(LC_ALL=C readelf -h "\$image" | awk '/Start of section headers/ { start = \$5 } /Size of section headers/ { size = \$5 } /Number of section headers/ { count = \$5 } END { print start + size * count }')"
  rm -rf squashfs-root
  unsquashfs -q -o "\$offset" -d squashfs-root "\$image"
}

package() {
  local files="\$srcdir/squashfs-root"
  local app=/opt/digisensus-recorder
  install -d "\$pkgdir\$app" "\$pkgdir/usr/bin"
  cp -a "\$files/usr/lib/digisensus-recorder/." "\$pkgdir\$app/"
  printf 'aur\n' > "\$pkgdir\$app/install-source"
  ln -s "\$app/digisensus-recorder" "\$pkgdir/usr/bin/digisensus-recorder"
  ln -s "\$app/recorder" "\$pkgdir/usr/bin/recorder"
  sed '/^X-AppImage-Version=/d' "\$files/com.digisensus.recorder.desktop" > "\$srcdir/com.digisensus.recorder.desktop"
  install -Dm644 -t "\$pkgdir/usr/share/applications" "\$srcdir/com.digisensus.recorder.desktop"
  install -Dm644 -t "\$pkgdir/usr/share/icons/hicolor/256x256/apps" "\$files/com.digisensus.recorder.png"
  install -Dm644 -t "\$pkgdir/usr/share/licenses/\$pkgname" \\
    "\$files/usr/share/licenses/digisensus-recorder/LICENSE" "\$files/usr/share/licenses/digisensus-recorder/NOTICE"
}
PKGBUILD

{
    printf 'pkgbase = %s\n' "$NAME"
    printf '\tpkgdesc = %s\n' "$DESCRIPTION"
    printf '\tpkgver = %s\n' "$VERSION"
    printf '\tpkgrel = %s\n' "$RELEASE"
    printf '\turl = %s\n' "$SITE"
    listed arch x86_64 aarch64
    listed license GPL-3.0-only
    listed makedepends squashfs-tools
    listed depends "${DEPENDS[@]}"
    listed optdepends "${OPTIONAL[@]}"
    listed provides digisensus-recorder
    listed conflicts digisensus-recorder
    listed options '!strip' '!debug'
    printf '\tsource_x86_64 = digisensus-recorder-%s-%s-x64.AppImage::%s/v%s/Digisensus-Recorder-%s-%s-x86_64.AppImage\n' \
        "$VERSION" "$BUILD" "$DOWNLOADS" "$VERSION" "$VERSION" "$BUILD"
    printf '\tsha256sums_x86_64 = %s\n' "$X64_SUM"
    printf '\tsource_aarch64 = digisensus-recorder-%s-%s-arm64.AppImage::%s/v%s/Digisensus-Recorder-%s-%s-aarch64.AppImage\n' \
        "$VERSION" "$BUILD" "$DOWNLOADS" "$VERSION" "$VERSION" "$BUILD"
    printf '\tsha256sums_aarch64 = %s\n' "$ARM_SUM"
    printf '\npkgname = %s\n' "$NAME"
} > "$OUT/.SRCINFO"

echo "Wrote $OUT/PKGBUILD and $OUT/.SRCINFO"
[ "${PUSH:-0}" == 1 ] || exit 0
[ -n "${AUR:-}" ] || { echo "PUSH=1 needs AUR, a clone of ssh://aur@aur.archlinux.org/$NAME.git" >&2; exit 1; }
git -C "$AUR" add PKGBUILD .SRCINFO
if git -C "$AUR" diff --cached --quiet; then
    echo "The AUR package already has $VERSION (build $BUILD)."
    exit 0
fi
git -C "$AUR" commit -q -m "$VERSION"
git -C "$AUR" push -q origin HEAD:master
echo "Pushed $NAME $VERSION to the AUR."
