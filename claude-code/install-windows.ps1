# Windows equivalent of install-ubuntu.sh + install-unity-ubuntu.sh. Safe to re-run.
param(
    [switch]$Check,
    [string]$Version = '6000.0.85f2',
    [string]$Changeset = 'b028303d8e7d'
)
$ErrorActionPreference = 'Stop'
$hub = 'C:\Program Files\Unity Hub\Unity Hub.exe'

function Find-UnityEditor {
    Get-ChildItem 'C:\Program Files\Unity\Hub\Editor\*\Editor\Unity.exe' -ErrorAction SilentlyContinue |
        Sort-Object FullName | Select-Object -Last 1 -ExpandProperty FullName
}

$freeGB = [math]::Round((Get-PSDrive C).Free / 1GB)
Write-Output "CPU: $env:PROCESSOR_ARCHITECTURE | Free disk: $freeGB GB"
if ($freeGB -lt 25) { Write-Warning 'Less than 25 GB free. The Unity install may fill the disk.' }
foreach ($tool in 'git', 'gh', 'python', 'ffmpeg', 'jq', 'magick') {
    $found = Get-Command $tool -ErrorAction SilentlyContinue
    Write-Output ("{0}: {1}" -f $tool, $(if ($found) { $found.Source } else { 'missing' }))
}
$editor = Find-UnityEditor
Write-Output "Unity Editor: $(if ($editor) { $editor } else { 'missing' })"
if ($Check) { return }

if (-not (Get-Command ffmpeg -ErrorAction SilentlyContinue)) {
    if (Get-Command winget -ErrorAction SilentlyContinue) {
        winget install --id Gyan.FFmpeg -e --accept-source-agreements --accept-package-agreements
    } else {
        # npm needs no admin rights. The binary is not added to PATH.
        npm install -g ffmpeg-static
        Write-Output "ffmpeg: $(npm root -g)\ffmpeg-static\ffmpeg.exe"
    }
}

if (-not $editor) {
    if (-not (Test-Path $hub)) { throw "Unity Hub not found at $hub" }
    # Unity Hub is a GUI executable, so piping makes PowerShell wait for it.
    & $hub -- --headless install --version $Version --changeset $Changeset | Out-Host
    $editor = Find-UnityEditor
    if (-not $editor) { throw 'Unity Editor install did not produce Unity.exe' }
}
Write-Output "Ready: $editor"
