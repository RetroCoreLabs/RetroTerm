#
# SPDX-License-Identifier: MIT
# Copyright (c) 1985-2026 Ronny Hansen
# RetroCore Labs - https://github.com/RetroCoreLabs/RetroTerm
# RetroTerm - Connecting today's machines to yesterday's systems
#

# Makes the tour GIFs in docs\images\tour again: runs the Showcase tests (headless, nothing
# appears on the screen, the user's settings are not touched), which write numbered frames to
# src\tests\RetroTerm.Tests\Avalonia\images\showcase\<tour>\, and turns each folder into
# docs\images\tour\<tour>.gif with ffmpeg. Needs ffmpeg on the PATH and the conformance corpora
# fetched (tools\fetch-conformance-corpora.ps1). Run from anywhere. Method taken from
# RetroCommander's src\eng\make-showcase-pictures.ps1.

param(
    # One tour test name (for example DecAndTektronixGraphics), or empty for all.
    [string]$Tour = ''
)

$ErrorActionPreference = 'Stop'
$src = Split-Path -Parent $PSScriptRoot
$repo = Split-Path -Parent $src
$tests = Join-Path $src 'tests\RetroTerm.Tests'
$frames = Join-Path $tests 'Avalonia\images\showcase'
$out = Join-Path $repo 'docs\images\tour'

$filter = 'Category=Showcase'
if ($Tour) { $filter = "Category=Showcase&FullyQualifiedName~$Tour" }

dotnet build (Join-Path $tests 'RetroTerm.Tests.csproj') -nodeReuse:false -v q
if ($LASTEXITCODE -ne 0) { throw 'the build failed' }
dotnet test (Join-Path $tests 'RetroTerm.Tests.csproj') --no-build -nodeReuse:false --filter $filter
if ($LASTEXITCODE -ne 0) { throw 'the showcase tests failed' }

New-Item -ItemType Directory -Force $out | Out-Null
foreach ($folder in Get-ChildItem $frames -Directory) {
    # Frames can differ in size (the keyboard window for a TDV and for an IBM tab), so each is
    # first fitted into 960 by 600 and padded with the dark window grey, one file at a time:
    # fitting inside the GIF step makes ffmpeg write every frame whole after a size change
    # (RetroCommander measured a 0.5 MB tour coming out at 24 MB that way).
    $fitted = Join-Path $folder.FullName 'fitted'
    if (Test-Path $fitted) { Remove-Item $fitted -Recurse -Force }
    New-Item -ItemType Directory -Force $fitted | Out-Null
    foreach ($frame in Get-ChildItem $folder.FullName -Filter '*.png') {
        ffmpeg -v error -y -i $frame.FullName `
            -vf 'scale=960:600:force_original_aspect_ratio=decrease:flags=lanczos,pad=960:600:(ow-iw)/2:(oh-ih)/2:color=0x1e1f22,format=rgb24' `
            (Join-Path $fitted $frame.Name)
        if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed on $($frame.FullName)" }
    }

    # One frame every 0.8 s (a held frame is written several times by the tour), a palette made
    # from the frames themselves. No fps=10 step: it repeats every frame eight times, and the
    # printed sheets then made a 12 MB GIF instead of 1.6 MB (measured 20 December 2026).
    ffmpeg -v error -y -framerate 1.25 -i (Join-Path $fitted '%03d.png') `
        -vf 'split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=none' `
        -loop 0 (Join-Path $out ($folder.Name + '.gif'))
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed on the $($folder.Name) tour" }
    $size = (Get-Item (Join-Path $out ($folder.Name + '.gif'))).Length
    '{0}.gif  {1:N0} KB' -f $folder.Name, ($size / 1KB)
}
