#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
tools=${CLEARFRAME_BUILD_TOOLS:-${ANDROID_HOME:-}/build-tools/35.0.0}
platform=${CLEARFRAME_ANDROID_JAR:-${ANDROID_HOME:-}/platforms/android-35/android.jar}
out=build/android
mkdir -p "$out/classes" "$out/dex"
(cd web && npm ci --ignore-scripts --no-audit --no-fund && npm run build)
"$tools/aapt2" compile --dir android/res -o "$out/resources.zip"
"$tools/aapt2" link -I "$platform" --manifest android/AndroidManifest.xml -A build/web -o "$out/base.apk" "$out/resources.zip"
javac -encoding UTF-8 -source 8 -target 8 -bootclasspath "$platform" -d "$out/classes" android/src/com/eightbittrade/clearframe/MainActivity.java
(cd "$out/classes" && zip -q -r "$root/$out/classes.jar" .)
"$tools/d8" --min-api 29 --lib "$platform" --output "$out/dex" "$out/classes.jar"
(cd "$out/dex" && zip -q -j "$root/$out/base.apk" classes.dex)
"$tools/zipalign" -f 4 "$out/base.apk" "$out/ClearFrame-unsigned.apk"
