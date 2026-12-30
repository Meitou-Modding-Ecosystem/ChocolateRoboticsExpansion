<#
.SYNOPSIS
Builds armour-rig.blend, the template to place and weight new armour in (tools/ArmourImport/template/README.md).

.DESCRIPTION
The man, his skeleton in the T-pose, the game's clips as actions, his body hidden as under a cuirass, and the Kenshi tab (bind.py) stored
in the file. The body and clips are converted from the game's files, so the .blend is never committed: build it on your own machine, and
again whenever bind.py or rig.py change (git pull, then run this).

.PARAMETER Body
The man as a .glb skinned to the game's Bip01 skeleton, such as the Meshy kit's body\greenlander_male.glb (docs/armour-models.md). Left
out, the game's own human_male.mesh is read with PZA's Kenshi Motion Lab and given the game's skin.

.PARAMETER MotionLab
A clone of PZA's Kenshi Motion Lab, used when -Body is left out. Default: PZAKenshiMotionLab beside this repository, cloned when missing.

.PARAMETER Clips
A clips.json written by `ArmourImport clips`. Left out, it is written from the game (KENSHI_PATH, or Steam's default path).

.PARAMETER Out
Where to write the .blend. Default: armour-rig.blend beside this script (git-ignored).

.PARAMETER Blender
blender.exe. Default: the newest under Program Files\Blender Foundation, or blender on the PATH.
#>
param(
    [string]$Body,
    [string]$MotionLab,
    [string]$Clips,
    [string]$Out,
    [string]$Blender
)
$ErrorActionPreference = 'Stop'
if (-not $Out) { $Out = Join-Path $PSScriptRoot 'armour-rig.blend' }
$tools = Split-Path $PSScriptRoot
$game = if ($env:KENSHI_PATH) { $env:KENSHI_PATH } else { "${env:ProgramFiles(x86)}\Steam\steamapps\common\Kenshi" }

if ($Body) { $Body = (Resolve-Path $Body).Path }
else {
    $Body = Join-Path $game 'data\character\meshes\human\human_male.mesh'
    if (-not (Test-Path $Body)) { throw "No game body at ${Body}: set KENSHI_PATH, or pass -Body" }
    if (-not $MotionLab) { $MotionLab = Join-Path (Split-Path (Split-Path (Split-Path $tools))) 'PZAKenshiMotionLab' }
    if (-not (Test-Path (Join-Path $MotionLab 'motionlab'))) {
        git clone https://github.com/Meitou-Modding-Ecosystem/PZAKenshiMotionLab $MotionLab
        if ($LASTEXITCODE) { throw 'Cloning Motion Lab failed' }
    }
    $env:MOTIONLAB = (Resolve-Path $MotionLab).Path
}

if (-not $Blender) {
    $Blender = Get-ChildItem "$env:ProgramFiles\Blender Foundation\*\blender.exe" -ErrorAction SilentlyContinue |
        Sort-Object { [version]($_.Directory.Name -replace '[^\d.]', '') } | Select-Object -Last 1 -ExpandProperty FullName
    if (-not $Blender) { $Blender = (Get-Command blender -ErrorAction Stop).Source }
}

if (-not $Clips) {
    $skeleton = Join-Path $game 'data\character\meshes\male_skeleton\male_skeleton.skeleton'
    if (-not (Test-Path $skeleton)) { throw "No game skeleton at ${skeleton}: set KENSHI_PATH, or pass -Clips" }
    $Clips = Join-Path ([IO.Path]::GetTempPath()) 'armour-rig-clips.json'
    dotnet run --project $tools -c Release -- clips $skeleton $Clips 30 `
        'jog lower+jog upper' 'run lower+run upper' 'walk lower+walk upper' 'crouch walk' 'sitting chair' idle_stand_normal
    if ($LASTEXITCODE) { throw 'ArmourImport clips failed' }
}

# rig.py saves over its out file: write beside it first, so a failed build leaves the old template alone.
$new = "$Out.new.blend"
& $Blender -b --factory-startup --python (Join-Path $tools 'blender\rig.py') -- $Body $Clips $new
if ($LASTEXITCODE -or -not (Test-Path $new)) { throw 'Blender did not write the template' }
if (Test-Path $Out) { Move-Item -Force $Out "$Out.bak" }
Move-Item $new $Out
Remove-Item "$new*" -ErrorAction SilentlyContinue
Write-Host "Wrote $Out"
