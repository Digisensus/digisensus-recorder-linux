#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"

STEP="${1:-all}"
[[ "$STEP" =~ ^(all|files|appimage)$ ]] || { echo "usage: package.sh [files|appimage]" >&2; exit 1; }
VERSION="${VERSION:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)}"
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "Set VERSION (e.g. 1.0.0)" >&2; exit 1; }
BUILD="${BUILD:-$(sed -n 's:.*<AppBuild>\(.*\)</AppBuild>.*:\1:p' Directory.Build.props)}"
[[ "$BUILD" =~ ^[0-9]+$ ]] || { echo "Set BUILD (a whole number, higher than the last release)" >&2; exit 1; }
RID="${RID:-linux-x64}"
RUNTIME_RELEASE=20251108
case "$RID" in
    linux-x64)
        ARCH=x64
        MACHINE=x86_64
        RUNTIME_NAME=runtime-x86_64
        RUNTIME_SHA256=2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d
        ;;
    linux-arm64)
        ARCH=arm64
        MACHINE=aarch64
        RUNTIME_NAME=runtime-aarch64
        RUNTIME_SHA256=00cbdfcf917cc6c0ff6d3347d59e0ca1f7f45a6df1a428a0d6d8a78664d87444
        ;;
    *) echo "RID is linux-x64 or linux-arm64" >&2; exit 1 ;;
esac
RUNTIME_URL="https://github.com/AppImage/type2-runtime/releases/download/$RUNTIME_RELEASE/$RUNTIME_NAME"
RUNTIME="${RUNTIME:-dist/runtime-$RUNTIME_RELEASE/$RUNTIME_NAME}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 AVALONIA_TELEMETRY_OPTOUT=1

ID=com.digisensus.recorder
STAGE="${STAGE:-dist/AppDir-$RID}"
APP="$STAGE/usr/lib/digisensus-recorder"
SQUASHFS="dist/Digisensus-Recorder-$VERSION-$BUILD-$MACHINE.squashfs"
APPIMAGE="dist/Digisensus-Recorder-$VERSION-$BUILD-$MACHINE.AppImage"
PACKAGING_IMAGE="${PACKAGING_IMAGE:-digisensus-recorder-packaging}"

sha256() {
    if command -v sha256sum >/dev/null; then sha256sum "$1" | cut -d' ' -f1; else shasum -a 256 "$1" | cut -d' ' -f1; fi
}

files() {
    rm -rf "$STAGE"
    dotnet publish src/DigisensusRecorder.App -c Release -r "$RID" --self-contained -p:DebugType=none -p:Version="$VERSION" -p:AppBuild="$BUILD" \
        ${UPDATE_PUBLIC_KEY:+-p:UpdatePublicKey="$UPDATE_PUBLIC_KEY"} -o "$APP"
    dotnet publish shared/src/DigisensusRecorder.Cli -c Release -r "$RID" --self-contained -p:DebugType=none -p:Version="$VERSION" -p:AppBuild="$BUILD" \
        -o "$APP"
    grep -q DigisensusRecorder.Core "$APP/recorder.deps.json" || { echo "The recorder command in $APP does not know its own libraries" >&2; exit 1; }
    ICU="$(sed -n 's:.*System.Globalization.AppLocalIcu" Value="\([0-9.]*\)".*:\1:p' src/DigisensusRecorder.App/DigisensusRecorder.App.csproj)"
    [ -n "$ICU" ] && [ -f "$APP/libicuuc.so.$ICU" ] || { echo "The app's own ICU $ICU is not in $APP" >&2; exit 1; }
    python3 - "$APP/recorder.runtimeconfig.json" "$ICU" <<'PYTHON'
import json, sys
path, icu = sys.argv[1], sys.argv[2]
with open(path) as file:
    config = json.load(file)
config["runtimeOptions"].setdefault("configProperties", {})["System.Globalization.AppLocalIcu"] = icu
with open(path, "w") as file:
    json.dump(config, file, indent=2)
PYTHON

    grep -q "<release version=\"$VERSION\"" "packaging/$ID.metainfo.xml" \
        || { echo "packaging/$ID.metainfo.xml has no release $VERSION: add it to its <releases>" >&2; exit 1; }
    mkdir -p "$STAGE/usr/bin" "$STAGE/usr/share/applications" "$STAGE/usr/share/icons/hicolor/256x256/apps" \
        "$STAGE/usr/share/licenses/digisensus-recorder" "$STAGE/usr/share/metainfo"
    cp "packaging/$ID.metainfo.xml" "$STAGE/usr/share/metainfo/$ID.metainfo.xml"
    cp packaging/AppRun "$STAGE/AppRun"
    cp packaging/$ID.desktop "$STAGE/$ID.desktop"
    echo "X-AppImage-Version=$VERSION" >> "$STAGE/$ID.desktop"
    cp src/DigisensusRecorder.App/Assets/AppIcon.png "$STAGE/$ID.png"
    cp LICENSE NOTICE "$STAGE/usr/share/licenses/digisensus-recorder/"
    ln -s ../lib/digisensus-recorder/digisensus-recorder "$STAGE/usr/bin/digisensus-recorder"
    ln -s ../lib/digisensus-recorder/recorder "$STAGE/usr/bin/recorder"
    ln -s "$ID.png" "$STAGE/.DirIcon"
    ln -s "../../../$ID.desktop" "$STAGE/usr/share/applications/$ID.desktop"
    ln -s "../../../../../../$ID.png" "$STAGE/usr/share/icons/hicolor/256x256/apps/$ID.png"
    ln -s ../../../lib/digisensus-recorder/Licenses "$STAGE/usr/share/licenses/digisensus-recorder/third-party"

    find "$STAGE" -type d -exec chmod 755 {} +
    find "$STAGE" -type f -exec chmod 644 {} +
    chmod 755 "$STAGE/AppRun" "$APP/digisensus-recorder" "$APP/recorder" "$APP/createdump"
}

runtime() {
    if [ ! -f "$RUNTIME" ]; then
        echo "Downloading $RUNTIME_URL"
        mkdir -p "$(dirname "$RUNTIME")"
        curl --fail --location --silent --show-error --output "$RUNTIME.part" "$RUNTIME_URL"
        mv "$RUNTIME.part" "$RUNTIME"
    fi
    local found
    found="$(sha256 "$RUNTIME")"
    [ "$found" == "$RUNTIME_SHA256" ] || {
        echo "$RUNTIME is not $RUNTIME_NAME of type2-runtime $RUNTIME_RELEASE: its SHA-256 is $found, expected $RUNTIME_SHA256" >&2
        exit 1
    }
}

squashfs() {
    local options=(-root-owned -noappend -no-xattrs -comp zstd -Xcompression-level 19 -no-progress -quiet)
    rm -f "$SQUASHFS"
    if command -v mksquashfs >/dev/null; then
        mksquashfs "$STAGE" "$SQUASHFS" "${options[@]}"
    elif command -v docker >/dev/null; then
        [[ "$STAGE" != /* ]] || { echo "Without mksquashfs here, STAGE must be a folder inside this one" >&2; exit 1; }
        docker image inspect "$PACKAGING_IMAGE" >/dev/null 2>&1 || docker build --quiet --tag "$PACKAGING_IMAGE" packaging
        docker run --rm --user "$(id -u):$(id -g)" --volume "$PWD:/work" --workdir /work ${SOURCE_DATE_EPOCH:+--env SOURCE_DATE_EPOCH} \
            "$PACKAGING_IMAGE" mksquashfs "$STAGE" "$SQUASHFS" "${options[@]}"
    else
        echo "Packaging needs mksquashfs (squashfs-tools), or Docker to run it in" >&2
        exit 1
    fi
}

appimage() {
    [ -x "$STAGE/AppRun" ] || { echo "No app files in $STAGE: run the files step first" >&2; exit 1; }
    runtime
    squashfs
    rm -f "$APPIMAGE"
    cat "$RUNTIME" "$SQUASHFS" > "$APPIMAGE"
    chmod 755 "$APPIMAGE"
    rm -f "$SQUASHFS"
    ls -lh "$APPIMAGE"
}

case "$STEP" in
    all)
        files
        appimage
        ;;
    files) files ;;
    appimage) appimage ;;
esac
