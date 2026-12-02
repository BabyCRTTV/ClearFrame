# ClearFrame

Inspect photo metadata and save lossless copies on Windows, Android, or in your browser. ClearFrame removes camera details, GPS coordinates, AI-generation tags and embedded content credentials. Processing stays on your device.

**[Open the web cleaner](https://babycrttv.github.io/ClearFrame/)** · [Android APK](https://github.com/BabyCRTTV/ClearFrame/releases/download/android-v1.0.0/ClearFrame-Android.apk) · [Windows x64 installer](https://github.com/BabyCRTTV/ClearFrame/releases/download/v1.0.0/ClearFrame-Setup-x64.exe)

Add your photos, review their metadata, then choose **Save clean copies**. On Windows, select an output folder. On Android, find your copies in **Downloads/ClearFrame**. The browser downloads one image or a ZIP for a batch.

## Image handling

| Input | Output |
| --- | --- |
| JPEG, PNG, WebP, AVIF, HEIC / HEIF | Same format, without re-encoding |
| Animated PNG and WebP | Original animation and timing |

The default removes EXIF private fields, XMP, IPTC, Photoshop metadata, JUMBF (including C2PA), comments and custom PNG text. Display-related information such as orientation and color profiles is retained. The camera menu can preserve original EXIF (including GPS) or add clearly marked placeholder camera details to JPEGs. Select a photo name to see its detected fields in the browser or Android app. On Windows, double-click the photo.

Each save compares a SHA-256 hash of encoded image data before and after cleaning. Unsupported structures and compound JPEGs with linked HDR gain maps are skipped when ClearFrame cannot guarantee the result. Visible watermarks, pixel-level signals and a platform’s own labeling decisions are outside the scope of file metadata cleaning.

## Windows

Requires x64 Windows 10 or 11 with .NET Framework 4.7.2 or later. The per-user installer includes the metadata engine, an optional desktop shortcut and a Windows uninstall entry. The app runs without an account, network requests, ads or telemetry.

## Build

Run `./build.ps1` in PowerShell on Windows with NSIS 3 installed. It verifies the official ExifTool 13.64 archive against its pinned SHA-256 checksum and compiles the WinForms application using the Windows .NET Framework compiler. The release workflow tests the installer, launches the window, cleans sample images, tests uninstallation and scans the final package with Microsoft Defender before publishing.

ExifTool is by Phil Harvey. The installer includes the upstream Windows distribution, its notices and the bundled Perl licenses. See [ExifTool](https://exiftool.org/) for the source and distribution details.

## Android and browser

[Use ClearFrame in your browser](https://babycrttv.github.io/ClearFrame/) or [download the Android APK](https://github.com/BabyCRTTV/ClearFrame/releases/download/android-v1.0.0/ClearFrame-Android.apk). Both use the same ExifTool version, camera options and encoded-image verification as the desktop application. The browser saves individual photos or a ZIP for batches. Android saves each verified photo to **Downloads/ClearFrame**.

The Android app requires Android 10 or newer and a current Android System WebView. All application assets and the photo engine are packaged in the APK. The app requests no internet or broad storage permission. Its layout adjusts for narrow cover screens, tablets and unfolded devices.

For the site, run `npm ci && npm run build && npm test` in `web` with Node 24. Serve `build/web` from the repository root. For Android, run `bash android/build.sh` with a JDK, Android SDK Platform 35 and Build Tools 35.0.0. Sign the aligned APK in `build/android` with the publisher's private release key. The Android CI smoke test uses a separate temporary test key. The browser engine is supplied by [exiftool-wasm](https://github.com/colorhythm/exiftool-wasm) and ZIP downloads by [fflate](https://github.com/101arrowz/fflate).
