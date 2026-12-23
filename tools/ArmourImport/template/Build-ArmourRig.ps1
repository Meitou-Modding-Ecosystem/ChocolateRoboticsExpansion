<#
.SYNOPSIS
Builds armour-rig.blend, the template to place and weight new armour in (tools/ArmourImport/template/README.md).

.DESCRIPTION
The man, his skeleton in the T-pose, the game's clips as actions, his body hidden as under a cuirass, and the Kenshi tab (bind.py) stored
in the file. The body and clips are converted from the game's files, so the .blend is never committed: build it on your own machine, and
again whenever bind.py or rig.py change (git pull, then run this).

.PARAMETER Body
The man as a .glb skinned to the game's Bip01 skeleton: the Meshy kit's body\greenlander_male.glb (docs/armour-models.md).

.PARAMETER Clips
A clips.json written by `ArmourImport clips`. Left out, it is written from the game (KENSHI_PATH, or Steam's default path).

.PARAMETER Out
Where to write the .blend. Default: armour-rig.blend beside this script (git-ignored).

.PARAMETER Blender
blender.exe. Default: the newest under Program Files\Blender Foundation, or blender on the PATH.
#>
param(
    [Parameter(Mandatory)][string]$Body,
    [string]$Clips,
    [string]$Out,
    [string]$Blender
)
$ErrorActionPreference = 'Stop'
if (-not $Out) { $Out = Join-Path $PSScriptRoot 'armour-rig.blend' }
$tools = Split-Path $PSScriptRoot
$Body = (Resolve-Path $Body).Path

if (-not $Blender) {
    $Blender = Get-ChildItem "$env:ProgramFiles\Blender Foundation\*\blender.exe" -ErrorAction SilentlyContinue |
        Sort-Object { [version]($_.Directory.Name -replace '[^\d.]', '') } | Select-Object -Last 1 -ExpandProperty FullName
    if (-not $Blender) { $Blender = (Get-Command blender -ErrorAction Stop).Source }
}

if (-not $Clips) {
    $game = if ($env:KENSHI_PATH) { $env:KENSHI_PATH } else { "${env:ProgramFiles(x86)}\Steam\steamapps\common\Kenshi" }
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
