# Builds armour-rig.blend, the empty file to place and bind armour in (README.md), from your own Kenshi install: the game's man, his
# skeleton and clips stay out of the repository.
#   powershell -ExecutionPolicy Bypass -File tools\ArmourImport\blender\make-template.ps1 [-Kenshi <install>] [-MotionLab <clone>] [-Blender <blender.exe>] [-Out <file>]
param(
    [string]$Kenshi = $(if ($env:KENSHI_PATH) { $env:KENSHI_PATH } else { 'C:\Program Files (x86)\Steam\steamapps\common\Kenshi' }),
    [string]$MotionLab = $(Join-Path (Split-Path (Resolve-Path "$PSScriptRoot\..\..\..")) 'PZAKenshiMotionLab'),
    [string]$Blender = $(if (Get-Command blender -ErrorAction SilentlyContinue) { 'blender' } else {
        Get-ChildItem 'C:\Program Files\Blender Foundation\*\blender.exe' -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -Last 1 -ExpandProperty FullName }),
    [string]$Out = $(Join-Path $PSScriptRoot 'armour-rig.blend')
)
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path "$PSScriptRoot\..\..\.."
$meshes = Join-Path $Kenshi 'data\character\meshes'

if (-not (Test-Path (Join-Path $meshes 'human\human_male.mesh'))) { throw "No Kenshi install at $Kenshi (pass -Kenshi)" }
if (-not $Blender) { throw 'No Blender found (pass -Blender)' }
if (-not (Test-Path (Join-Path $MotionLab 'motionlab'))) {
    git clone https://github.com/Meitou-Modding-Ecosystem/PZAKenshiMotionLab $MotionLab
    if ($LASTEXITCODE) { throw 'Cloning Motion Lab failed' }
}

$clips = Join-Path ([IO.Path]::GetTempPath()) 'armour-rig-clips.json'
dotnet run --project (Join-Path $repo 'tools\ArmourImport') -- clips (Join-Path $meshes 'male_skeleton\male_skeleton.skeleton') $clips 30 `
    'jog lower+jog upper' 'run lower+run upper' 'walk lower+walk upper' 'crouch walk' 'sitting chair' idle_stand_normal
if ($LASTEXITCODE) { throw 'Reading the clips failed' }

$env:MOTIONLAB = $MotionLab
& $Blender -b --python (Join-Path $PSScriptRoot 'rig.py') -- (Join-Path $meshes 'human\human_male.mesh') $clips $Out
if ($LASTEXITCODE) { throw 'Blender failed' }
Remove-Item $clips
Write-Host "Built $Out"
