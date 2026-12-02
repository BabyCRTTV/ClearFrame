$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$build = Join-Path $PSScriptRoot 'build'
$engine = Join-Path $build 'engine'
New-Item -ItemType Directory -Force $build | Out-Null
$zip = Join-Path $build 'exiftool-13.64_64.zip'
$expected = '72c29c44d1e860eebcaefa71692d979af9858fe9a6d7d791a5e7f1dac77804af'
if (!(Test-Path $zip)) {
    & curl.exe -fL --retry 3 --max-time 180 'https://downloads.sourceforge.net/project/exiftool/exiftool-13.64_64.zip' -o $zip
    if ($LASTEXITCODE) { throw 'Could not download the official ExifTool package.' }
}
if ((Get-FileHash $zip).Hash -ne $expected) { throw 'ExifTool checksum mismatch.' }
if (Test-Path $engine) { Remove-Item -Recurse -Force $engine }
Expand-Archive $zip -DestinationPath $build -Force
Move-Item "$build/exiftool-13.64_64" $engine
Rename-Item -LiteralPath "$engine/exiftool(-k).exe" -NewName 'exiftool.exe'

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs = '/r:System.dll','/r:System.Core.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll'
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /win32manifest:src\app.manifest /win32icon:src\ClearFrame.ico /out:build\ClearFrame.exe @refs src\App.cs src\Metadata.cs
if ($LASTEXITCODE) { throw 'Application compilation failed.' }
& $csc /nologo /codepage:65001 /target:exe /out:build\Probe.exe @refs tests\Probe.cs src\Metadata.cs
if ($LASTEXITCODE) { throw 'Integration test compilation failed.' }
& $csc /nologo /codepage:65001 /target:exe /out:build\UiSmoke.exe @refs tests\UiSmoke.cs
if ($LASTEXITCODE) { throw 'UI test compilation failed.' }
# Remove only files installed by this package, including on uninstall from a custom test path.
$entries = foreach ($f in Get-ChildItem $engine -File -Recurse) {
    'Delete "$INSTDIR\engine' + $f.FullName.Substring($engine.Length) + '"'
}
$entries += foreach ($d in Get-ChildItem $engine -Directory -Recurse | Sort-Object { $_.FullName.Length } -Descending) {
    'RMDir "$INSTDIR\engine' + $d.FullName.Substring($engine.Length) + '"'
}
$entries += 'RMDir "$INSTDIR\engine"'
$entries | Set-Content "$build/engine-uninstall.nsh" -Encoding UTF8
$nsis = Get-Command makensis.exe -ErrorAction SilentlyContinue
if ($nsis) { $compiler = $nsis.Source } else { $compiler = "${env:ProgramFiles(x86)}\NSIS\makensis.exe" }
& $compiler /V2 installer\setup.nsi
if ($LASTEXITCODE) { throw 'Installer compilation failed.' }
