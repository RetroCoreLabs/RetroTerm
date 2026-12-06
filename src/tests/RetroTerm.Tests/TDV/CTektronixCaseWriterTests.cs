//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Emulators.Tektronix;
using RetroTerm.Core.Terminal.Graphics;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// Writes the points the C# Tektronix decoder finds in the byte streams of the C port's tests, so
/// that the C library (RetroTermWeb, c/docs/tektronix.md section 8 item 2) can be checked against
/// it by machine.
/// </summary>
/// <remarks>
/// <para>
/// Runs only when the environment variable <c>RT_C_REPO</c> names the <c>c</c> folder of the
/// RetroTermWeb checkout; without it the test does nothing, so the normal suite is not tied to
/// another repository. It reads every <c>tests/tek/**/*.bin</c> there and writes
/// <c>tests/tek/expected-csharp.txt</c>.
/// </para>
/// <para>
/// The format, one line per event, after a <c>file NAME MODEL</c> line per stream:
/// <c>move X Y</c> (a point that starts a figure), <c>draw X Y</c> (a line from the last point),
/// <c>point X Y</c> (point plot). X and Y are the decoder's own 10-bit values, before the TDV
/// board-dot scaling; <c>dots</c> is added when the TDV board's do-not-scale flag was on, and
/// <c>pattern N</c> when the line pattern was not solid (the <see cref="LinePattern"/> number).
/// </para>
/// <para>
/// Files whose name starts with <c>testserver-gfx-</c> followed by 5, 6 or 7 are plain Tektronix
/// (<see cref="Tek4014Emulator"/>); every other file is a TDV 2200 with the graphic option
/// (<see cref="TDV2200Emulator"/>), as the TestServer menu and the NOTIS-BG recordings say.
/// </para>
/// </remarks>
public class CTektronixCaseWriterTests
{
    /// <summary>
    /// The environment variable that names the C folder of the RetroTermWeb checkout.
    /// </summary>
    private const string CRepoVariable = "RT_C_REPO";

    /// <summary>
    /// The TestServer graphics menu entries that send plain Tektronix (GraphicsTestSuite.cs).
    /// </summary>
    private static readonly string[] PlainTektronix =
    {
        "testserver-gfx-5.bin", "testserver-gfx-6.bin", "testserver-gfx-7.bin",
    };

    [Fact]
    public void WritesThePointsOfEveryCTestStream()
    {
        string? cRepo = Environment.GetEnvironmentVariable(CRepoVariable);
        if (string.IsNullOrEmpty(cRepo)) return;

        string folder = Path.Combine(cRepo, "tests", "tek");
        Assert.True(Directory.Exists(folder), $"no folder {folder}");

        var files = Directory.GetFiles(folder, "*.bin", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/'))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
        Assert.NotEmpty(files);

        var output = new StringBuilder();
        output.Append("# Points of the C# Tektronix decoder for the streams in c/tests/tek.\n");
        output.Append("# Written by RetroTerm CTektronixCaseWriterTests; do not edit by hand.\n");
        foreach (string name in files)
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(folder, name));
            bool plain = PlainTektronix.Contains(Path.GetFileName(name));
            output.Append("file ").Append(name).Append(plain ? " tek4014" : " tdv2200").Append('\n');
            foreach (string line in plain ? PointsOfTek4014(bytes) : PointsOfTdv2200(bytes))
            {
                output.Append(line).Append('\n');
            }
        }
        File.WriteAllText(Path.Combine(folder, "expected-csharp.txt"), output.ToString());
    }

    private static List<string> PointsOfTek4014(byte[] bytes)
    {
        var lines = new List<string>();
        var emulator = new Tek4014Emulator();
        TektronixPlotter plotter = emulator.Plotter;

        // Subscribed after the plotter's own handler, which is what reads the flags; they are
        // changed by the decoder only after every handler has run.
        plotter.Vectors.PointReady += (x, y) =>
            lines.Add(Line(plotter.Vectors, x, y, plotter.CoordinatesAreDots, plotter.Pattern));
        emulator.ProcessData(bytes);
        return lines;
    }

    private static List<string> PointsOfTdv2200(byte[] bytes)
    {
        var lines = new List<string>();
        var emulator = new TDV2200Emulator(80, 24);
        NorskDataGraphicsModule module = emulator.GraphicsModule
            ?? throw new InvalidOperationException("the TDV 2200 has no graphic option");

        module.Vectors.PointReady += (x, y) =>
            lines.Add(Line(module.Vectors, x, y, module.CoordinatesAreDots, module.Pattern));
        emulator.ProcessData(bytes);
        return lines;
    }

    private static string Line(TektronixVectorDecoder vectors, int x, int y, bool dots,
        LinePattern pattern)
    {
        string kind = vectors.Mode == TektronixMode.PointPlot ? "point"
            : vectors.NextPointStartsAFigure ? "move" : "draw";
        var line = new StringBuilder();
        line.Append(kind).Append(' ')
            .Append(x.ToString(CultureInfo.InvariantCulture)).Append(' ')
            .Append(y.ToString(CultureInfo.InvariantCulture));
        if (dots) line.Append(" dots");
        if (pattern != LinePattern.Solid)
        {
            line.Append(" pattern ").Append(((int)pattern).ToString(CultureInfo.InvariantCulture));
        }
        return line.ToString();
    }
}
