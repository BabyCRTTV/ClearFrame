$ErrorActionPreference = 'Stop'
$service = Get-Service WinDefend -ErrorAction SilentlyContinue
if (!$service) {
    $feature = Install-WindowsFeature Windows-Defender
    if (!$feature.Success) { throw 'Microsoft Defender is unavailable on the build runner.' }
}
if ((Get-Service WinDefend).Status -ne 'Running') { Start-Service WinDefend }
try { Update-MpSignature }
catch {
    Write-Warning "Default signature update failed. Retrying from Microsoft's protection center."
    try { Update-MpSignature -UpdateSource MMPC }
    catch { Write-Warning "Checking the age of the installed definitions." }
}
$status = Get-MpComputerStatus
if (!$status.AntivirusSignatureLastUpdated -or $status.AntivirusSignatureAge -gt 2) {
    throw 'Defender requires current security intelligence for release scans.'
}
if (!$status.AntivirusEnabled -or !$status.AntivirusSignatureVersion) { throw 'Microsoft Defender is unavailable.' }
$scanner = Get-ChildItem "$env:ProgramData/Microsoft/Windows Defender/Platform/*/MpCmdRun.exe" -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
if (!$scanner) { $scanner = "$env:ProgramFiles/Windows Defender/MpCmdRun.exe" }
# Outside repository/build paths so runner build-directory exclusions do not affect this check.
$scanDir = Join-Path $env:TEMP ('ClearFrameScan-' + [guid]::NewGuid())
New-Item $scanDir -ItemType Directory | Out-Null
Copy-Item 'build/ClearFrame-Setup-x64.exe','build/ClearFrame.exe' $scanDir
Copy-Item 'build/engine' $scanDir -Recurse
& $scanner -Scan -ScanType 3 -File $scanDir -DisableRemediation
if ($LASTEXITCODE -ne 0) { throw "Defender scan returned $LASTEXITCODE." }
$hash = (Get-FileHash "$scanDir/ClearFrame-Setup-x64.exe").Hash
if ($hash -ne (Get-FileHash 'build/ClearFrame-Setup-x64.exe').Hash) { throw 'Scanned installer mismatch.' }
@("Microsoft Defender Antivirus", "Result: No threats reported", "UTC: $([datetime]::UtcNow.ToString('s'))Z", "Engine: $($status.AMEngineVersion)", "Security intelligence: $($status.AntivirusSignatureVersion)", "Installer SHA-256: $hash") | Set-Content build/Defender-scan.txt
Remove-Item $scanDir -Recurse -Force
