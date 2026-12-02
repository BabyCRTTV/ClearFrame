#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."
tools="$ANDROID_HOME/build-tools/35.0.0"
platform="$ANDROID_HOME/platforms/android-35/android.jar"
out="$PWD/build/android/test"
mkdir -p "$out/classes" "$out/dex" "$out/assets"
cp tests/fixtures/photo.{jpg,heic} "$out/assets/"
keytool -genkeypair -alias smoke -keystore "$out/test.p12" -storepass test-only -keypass test-only -dname CN=Smoke -keyalg RSA -validity 2
sign() { "$tools/apksigner" sign --ks "$out/test.p12" --ks-pass pass:test-only --out "$2" "$1"; }
sign build/android/ClearFrame-unsigned.apk "$out/app.apk"
"$tools/aapt2" link -I "$platform" --manifest android/test/AndroidManifest.xml -A "$out/assets" -o "$out/test-base.apk"
javac -source 8 -target 8 -bootclasspath "$platform:$tools/core-lambda-stubs.jar" -d "$out/classes" android/test/Smoke.java
(cd "$out/classes" && zip -qr "$out/test.jar" .)
"$tools/d8" --min-api 29 --lib "$platform" --output "$out/dex" "$out/test.jar"
(cd "$out/dex" && zip -qj "$out/test-base.apk" classes.dex)
"$tools/zipalign" -f 4 "$out/test-base.apk" "$out/test-aligned.apk"
sign "$out/test-aligned.apk" "$out/test.apk"
adb install "$out/app.apk"
adb install "$out/test.apk"
adb shell am instrument -w -r com.eightbittrade.clearframe.test/.Smoke | tee "$out/log.txt"
grep -q 'INSTRUMENTATION_CODE: -1' "$out/log.txt"
for ext in jpg heic; do
  adb pull "/sdcard/Download/ClearFrame/photo-clean.$ext" "$out/photo-clean.$ext"
  cmp "$out/photo-clean.$ext" "build/web-test/photo.$ext"
done
