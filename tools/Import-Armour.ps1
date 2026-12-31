<#
.SYNOPSIS
    Turns armour bound in a Blender rig file into a worn item's files for the game, with the newest Blendshi.

.DESCRIPTION
    Blendshi (https://github.com/Meitou-Modding-Ecosystem/Blendshi) is the armour tool: its Kenshi tab binds pieces to the game's skeleton,
    and its Export to Kenshi writes <Item>_male.mesh, <Item>_female.mesh, <Item>_d.dds and <Item>_n.dds. This script runs that export without
    opening Blender (docs/armour.md).

      1. Gets Blendshi: the clone beside this repo (..\Blendshi), cloned when missing and pulled to the newest -Branch (default beta) unless
         -NoUpdate. A clone with local changes is used as it is. -Blendshi names another checkout.
      2. Finds Blender: -Blender, else the newest blender.exe under Program Files\Blender Foundation, else blender on PATH.
      3. Runs Blendshi's scripts\to_kenshi.py on -Blend: the pieces named by -Pieces (default every bound piece) become the item -Item,
         written into -Out. Kenshi's folder is found by Blendshi (KENSHI_PATH, Steam, GOG); -Kenshi sets it.
      4. Checks that the four files were written, and fails if Blender wrote nothing.

    Works in Windows PowerShell 5.1 and PowerShell 7. Needs git and Blender 4.2 or newer.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\Import-Armour.ps1 -Blend $Rig -Item mymod_plate_helm -Out MyMod\items\plate -Pieces helm
#>
[CmdletBinding()]
param(
    # The rig file holding the bound pieces.
    [Parameter(Mandatory)] [string]$Blend,

    # The item's file name: letters, digits and underscores, such as mymod_plate_helm.
    [Parameter(Mandatory)] [string]$Item,

    # The folder the item's files go into, such as MyMod\items\plate.
    [Parameter(Mandatory)] [string]$Out,

    # The objects that make up the item; every bound piece in the file when left out.
    [string[]]$Pieces = @(),

    # The most pixels a side of the item's texture.
    [ValidateSet(512, 1024, 2048, 4096)] [int]$Size = 2048,

    # Green glass that glows in the dark: lenses or vials.
    [ValidateSet('none', 'lenses', 'vials')] [string]$Glow = 'none',

    # How bright the glow is, 128 to 254.
    [ValidateRange(128, 254)] [int]$GlowAlpha = 170,

    # A Blendshi checkout to use instead of the clone beside this repo.
    [string]$Blendshi = '',

    # The Blendshi branch to pull.
    [string]$Branch = 'beta',

    # Use the Blendshi checkout as it is, without cloning or pulling.
    [switch]$NoUpdate,

    # blender.exe, when it is not under Program Files.
    [string]$Blender = '',

    # The Kenshi folder, when Blendshi does not find it.
    [string]$Kenshi = '',

    # Print the Blender command line and run nothing.
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$BlendshiUrl = 'https://github.com/Meitou-Modding-Ecosystem/Blendshi.git'

function Invoke-Git {
    # git writes progress to stderr; Windows PowerShell 5.1 turns that into errors under Stop, so collect it as text.
    $ErrorActionPreference = 'Continue'
    $output = & git @args 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed:`n$($output -join "`n")" }
    return $output
}

function Get-BlendshiDir {
    if ($Blendshi) { return [IO.Path]::GetFullPath($Blendshi) }
    $repo = Split-Path -Parent $PSScriptRoot
    return [IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $repo) 'Blendshi'))
}

function Update-Blendshi([string]$Dir) {
    if (-not (Test-Path (Join-Path $Dir '.git'))) {
        if (Test-Path $Dir) { throw "$Dir exists but is not a git clone: move it, or pass -Blendshi <checkout> -NoUpdate" }
        Write-Host "Cloning Blendshi into $Dir"
        Invoke-Git clone --branch $Branch $BlendshiUrl $Dir | Out-Null
        return
    }

    if (Invoke-Git -C $Dir status --porcelain) {
        Write-Host "Blendshi at $Dir has local changes: using it as it is" -ForegroundColor DarkYellow
        return
    }

    Invoke-Git -C $Dir fetch origin $Branch | Out-Null
    $local = & git -C $Dir rev-parse --verify --quiet "refs/heads/$Branch"
    if ($local) { Invoke-Git -C $Dir checkout $Branch | Out-Null } else { Invoke-Git -C $Dir checkout -b $Branch "origin/$Branch" | Out-Null }
    try { Invoke-Git -C $Dir merge --ff-only "origin/$Branch" | Out-Null }
    catch { Write-Host "Blendshi's $Branch has commits of its own: using it as it is" -ForegroundColor DarkYellow }
    Write-Host "Blendshi $Branch at $((Invoke-Git -C $Dir rev-parse --short HEAD) -join '')"
}

function Find-Blender {
    if ($Blender) {
        if (-not (Test-Path $Blender)) { throw "No Blender at $Blender" }
        return [IO.Path]::GetFullPath($Blender)
    }

    $roots = @($env:ProgramFiles, ${env:ProgramFiles(x86)}) | Where-Object { $_ } | ForEach-Object { Join-Path $_ 'Blender Foundation' }
    $found = $roots | Where-Object { Test-Path $_ } | ForEach-Object { Get-ChildItem $_ -Directory } |
        Where-Object { Test-Path (Join-Path $_.FullName 'blender.exe') } |
        Sort-Object { if ($_.Name -match '(\d+)\.(\d+)') { [int]$Matches[1] * 1000 + [int]$Matches[2] } else { 0 } } -Descending |
        Select-Object -First 1
    if ($found) { return Join-Path $found.FullName 'blender.exe' }

    $onPath = Get-Command blender -ErrorAction SilentlyContinue
    if ($onPath) { return $onPath.Source }
    throw 'Blender not found: install Blender 4.2 or newer, or pass -Blender <blender.exe>'
}

function Get-BlenderArgs([string]$Script) {
    $list = @('-b', [IO.Path]::GetFullPath($Blend), '--python-exit-code', '1', '--python', $Script, '--',
        [IO.Path]::GetFullPath($Out), $Item, '--size', "$Size")
    if ($Pieces.Count) { $list += @('--pieces', ($Pieces -join ',')) }
    if ($Glow -ne 'none') { $list += @('--glow', $Glow, '--glow-alpha', "$GlowAlpha") }
    return $list
}

function Test-Written {
    $files = 'male.mesh', 'female.mesh', 'd.dds', 'n.dds' | ForEach-Object { Join-Path $Out "$($Item)_$_" }
    $missing = @($files | Where-Object { -not (Test-Path $_) })
    if ($missing.Count) { throw "Blender wrote no $(($missing | ForEach-Object { Split-Path -Leaf $_ }) -join ', '): see its output above" }
    $files | ForEach-Object { Write-Host "Wrote $_" -ForegroundColor Green }
}

if ($Item -notmatch '^\w+$') { throw "-Item takes letters, digits and underscores only: $Item" }
if (-not $DryRun -and -not (Test-Path $Blend)) { throw "No rig file at $Blend" }

$dir = Get-BlendshiDir
if (-not $NoUpdate) { Update-Blendshi $dir }
$script = Join-Path $dir (Join-Path 'scripts' 'to_kenshi.py')
if (-not (Test-Path $script)) { throw "No scripts\to_kenshi.py in $dir`: update that Blendshi checkout (run without -NoUpdate)" }

$blenderExe = Find-Blender
$arguments = Get-BlenderArgs $script
if ($DryRun) {
    Write-Output ((@($blenderExe) + $arguments | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }) -join ' ')
    return
}

New-Item -ItemType Directory -Force -Path $Out | Out-Null
$kept = $env:KENSHI_PATH, $env:PYTHONUNBUFFERED
try {
    if ($Kenshi) { $env:KENSHI_PATH = $Kenshi }

    # Unbuffered, so Blender's lines show even when it quits before flushing them.
    $env:PYTHONUNBUFFERED = '1'
    & $blenderExe @arguments
    if ($LASTEXITCODE -ne 0) { throw "Blender failed (exit $LASTEXITCODE): see its output above" }
}
finally {
    $env:KENSHI_PATH, $env:PYTHONUNBUFFERED = $kept
}
Test-Written
