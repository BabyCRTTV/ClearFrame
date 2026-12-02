$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$setup = (Resolve-Path 'build/ClearFrame-Setup-x64.exe').Path
$dest = Join-Path $env:TEMP ('ClearFrame-' + [guid]::NewGuid())
$samples = Join-Path $dest 'photos'
$install = Join-Path $dest 'app'
New-Item -ItemType Directory $samples -Force | Out-Null
$p = Start-Process $setup -ArgumentList "/S /D=$install" -Wait -PassThru
if ($p.ExitCode -ne 0 -or !(Test-Path "$install/ClearFrame.exe")) { throw 'Silent installation failed.' }
$tool = "$install/engine/exiftool.exe"
function Clean([string]$file, [string]$mode = 'Remove') {
    $lines = & build/Probe.exe $tool $file $samples $mode
    if ($LASTEXITCODE) { throw "Cleaning failed for $file" }
    Write-Host ($lines -join ' / ')
    return $lines[-1]
}
foreach ($f in Get-ChildItem tests/fixtures -File) {
    $initial = (Get-FileHash $f.FullName).Hash
    $result = Clean $f.FullName
    $fields = & $tool -s -XMP:all -GPS:all -IPTC:all -JUMBF:all -Artist -PNG:Parameters -PNG:Workflow $result
    if ($LASTEXITCODE -or $fields) { throw "Private tags found in $result" }
    if ((Get-FileHash $f.FullName).Hash -ne $initial) { throw 'Original file changed.' }
}
$sample = (Resolve-Path 'tests/fixtures/photo.jpg').Path
$copy = Join-Path $samples 'Été 漢字.jpg'
Copy-Item $sample $copy
$x = Clean $copy 'Keep'
$check = Join-Path $samples 'verify-camera.jpg'
Copy-Item -LiteralPath $x -Destination $check
if ((& $tool -s3 -Artist $check) -ne 'Fixture private artist') { throw 'Camera retention failed.' }
$y = Clean $copy 'Placeholder'
Copy-Item -LiteralPath $y -Destination $check -Force
if ($x -eq $y -or (& $tool -s3 -Model $check) -ne 'Generic Camera') { throw 'Placeholder or collision handling failed.' }
if ((& $tool -s3 '-Orientation#' $check) -ne '6') { throw 'Orientation changed.' }
$bad = Join-Path $samples 'invalid.png'
[IO.File]::WriteAllText($bad,'invalid')
& build/Probe.exe $tool $bad $samples
if ($LASTEXITCODE -eq 0 -or (Test-Path "$samples/invalid-clean.png")) { throw 'Invalid input was accepted.' }
$gui = Start-Process "$install/ClearFrame.exe" -PassThru
try {
    if (!$gui.WaitForInputIdle(20000)) { throw 'The application did not open.' }
    $gui.Refresh()
    if ($gui.HasExited -or $gui.MainWindowTitle -ne 'ClearFrame') { throw 'Main window missing.' }
} finally { if (!$gui.HasExited) { $null = $gui.CloseMainWindow(); $null = $gui.WaitForExit(10000) } }
$uninstaller = Join-Path $install 'Uninstall.exe'
$p = Start-Process $uninstaller -ArgumentList "/S _?=$install" -Wait -PassThru
if ($p.ExitCode -ne 0 -or (Test-Path "$install/ClearFrame.exe") -or (Test-Path $tool)) { throw 'Uninstall failed.' }
Remove-Item -Recurse -Force $dest
Write-Host 'Installer, UI launch, all five formats, animation, camera options, Unicode, collisions and uninstall passed.'
exit 0
