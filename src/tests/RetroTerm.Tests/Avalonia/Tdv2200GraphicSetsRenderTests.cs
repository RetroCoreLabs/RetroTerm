//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;
using Avalonia.Headless.XUnit;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Fonts;
using RetroTerm.Core.Terminal.Emulators;
using SkiaSharp;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// ESC A to ESC L followed by a character 20h-5Fh must draw the TDV 2200/9 S character
/// generator (U63, 965115 -2-) picture bank x 100h + quarter + (character - 20h).
/// </summary>
/// <remarks>
/// <para>
/// The rule was checked on 13 December 2026: the TDV 2200/9 S User's Guide, section 10.1 (scan
/// pages 32-33), prints every character of every set with its code, and every sample matched the
/// U63 dots (ESC A 20h = picture 100h '#', ESC B 20h = 140h A grave, ESC H 24h = 2C4h filled
/// heart, ESC L 20h = 3C0h the "not assigned" dot grid). ESC A-D are bank 1, ESC E-H bank 2,
/// ESC I-L bank 3; the quarter is 00h, 40h, 80h, C0h (U93 2996-2A16).
/// </para>
/// <para>
/// The picture expected for each cell is read straight from the font table (glyph n is U63 at
/// 16 times n; Tdv2200FontMatchesCharacterRomTests pins the ones that once differed), not through
/// the set lookup the renderer uses, so a wrong set mapping cannot pass. The font has no glyphs
/// 3FAh-3FFh; their U63 bytes are copied below. The repository holds no ROM files.
/// </para>
/// <para>
/// The emulator is driven with the bytes a host sends and the screen is the real
/// TerminalRenderer's picture, sampled at the centre of each font dot.
/// </para>
/// </remarks>
[Collection("Avalonia")]
public class Tdv2200GraphicSetsRenderTests
{
    private const int FirstCharacter = 0x20;
    private const int CharactersPerSet = 0x40;
    private const int Sets = 12;

    // U63 965115 -2- at 3FAh-3FFh (the font table stops at 3F9h): the "not assigned" dot grid.
    private static readonly ushort[] s_notAssignedGrid =
    {
        0x00, 0x54, 0x00, 0x00, 0x00, 0x54, 0x00, 0x00, 0x00, 0x54, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
    };

    [AvaloniaFact]
    public void EscAToEscL_DrawTheCharacterGeneratorPicturesTheUsersGuideShows()
    {
        var emulator = EmulatorFactory.CreateEmulator("TDV2200", 80, 25);
        var font = new FontTDV2200();
        ushort[] table = font.glyphs!;
        int dotWidth = font.Width;
        int dotRows = font.HeightToUse;

        // One set per screen row: 64 characters, then CR LF.
        byte[] host = new byte[Sets * ((CharactersPerSet * 3) + 2)];
        int n = 0;
        for (int set = 0; set < Sets; set++)
        {
            for (int c = 0; c < CharactersPerSet; c++)
            {
                host[n++] = 0x1B;
                host[n++] = (byte)('A' + set);
                host[n++] = (byte)(FirstCharacter + c);
            }
            host[n++] = 0x0D;
            host[n++] = 0x0A;
        }
        emulator.ProcessData(host);

        using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "tdv2200-esc-a-to-l",
            cellPixelWidth: dotWidth, cellPixelHeight: dotRows);

        // Paper colour from an empty cell below the sets (a dense picture is mostly ink, so a
        // cell's own most common colour cannot be trusted as paper).
        SKColor paper = shot.DominantColorInCell(20, 70);
        var wrong = new StringBuilder();
        int wrongCells = 0;
        for (int set = 0; set < Sets; set++)
        {
            int bank = (set / 4) + 1;
            int quarter = (set % 4) * 0x40;
            for (int c = 0; c < CharactersPerSet; c++)
            {
                int picture = (bank * 0x100) + quarter + c;
                int row = set;
                int column = c;
                int x0 = (int)Math.Round(column * shot.CellWidth);
                int y0 = (int)Math.Round(row * shot.CellHeight);
                double sx = shot.CellWidth / dotWidth;
                double sy = shot.CellHeight / dotRows;

                int bad = 0;
                for (int scan = 0; scan < dotRows; scan++)
                {
                    int bits = (picture * 16) + 16 <= table.Length && picture < 0x3FA
                        ? table[(picture * 16) + scan]
                        : s_notAssignedGrid[scan];
                    for (int dot = 0; dot < dotWidth; dot++)
                    {
                        bool want = (bits & (0x80 >> dot)) != 0;
                        SKColor p = shot.PixelAt(x0 + (int)((dot + 0.5) * sx), y0 + (int)((scan + 0.5) * sy));
                        bool ink = Math.Abs(p.Red - paper.Red) + Math.Abs(p.Green - paper.Green) + Math.Abs(p.Blue - paper.Blue) > 60;
                        if (want != ink)
                        {
                            bad++;
                        }
                    }
                }
                if (bad > 0)
                {
                    wrongCells++;
                    wrong.Append("ESC ").Append((char)('A' + set)).Append(' ')
                        .Append((FirstCharacter + c).ToString("X2")).Append("h (U63 picture ")
                        .Append(picture.ToString("X3")).Append("h): ").Append(bad).Append(" dots wrong\n");
                }
            }
        }

        Assert.True(wrongCells == 0, wrongCells + " of 768 cells do not show the U63 picture:\n" + wrong);
    }
}
