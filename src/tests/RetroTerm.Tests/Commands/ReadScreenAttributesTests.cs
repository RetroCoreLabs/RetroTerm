//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using System.Threading.Tasks;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Commands;

/// <summary>
/// READSCREEN attributes=true: how the screen looks, not only its text - each run of cells with
/// its colours as drawn and its style, and on a 3270 whether it is protected or input. Asked for by
/// Ronny on 26 December 2026 (PLAN.md Q3c), so an AI reading the screen over MCP sees highlighted
/// errors and input fields.
/// </summary>
public class ReadScreenAttributesTests
{
    // EW, WCC restore, SF protected "NAME", SF unprotected, IC (as StatusLineCommandTests).
    private static readonly byte[] FieldScreen =
    {
        Command3270.EraseWrite, 0x02,
        Order3270.StartField, 0x60, 0xD5, 0xC1, 0xD4, 0xC5,
        Order3270.StartField, 0x40,
        Order3270.InsertCursor,
    };

    private static async Task<string> ReadLook(TerminalSession session)
    {
        CommandResult result = await new ReadScreenCommand().ExecuteAsync(session,
            new CommandArgs().Set("attributes", "true"), TestContext.Current.CancellationToken);
        Assert.True(result.Success, result.Error);
        string output = result.Output ?? "";
        int at = output.IndexOf("\n[look]", System.StringComparison.Ordinal);
        Assert.True(at >= 0, "no [look] section in: " + output);
        return output.Substring(at + "\n[look]".Length).TrimStart('\n');
    }

    [Fact]
    public async Task RedBoldTextIsListedWithItsColourAndStyle()
    {
        using var session = new TerminalSession(new VT100Emulator(80, 24), "Look");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        // "ok " plain, then "ERROR" in bold red (SGR 1;31), then plain again.
        connection.SimulateReceive(Encoding.ASCII.GetBytes("ok \u001b[1;31mERROR\u001b[0m done"));
        await session.FlushAsync();

        string look = await ReadLook(session);

        // One run, columns 4 to 8, bold; the plain text around it is not listed.
        Assert.StartsWith("row 1 col 4-8: #", look);
        Assert.Contains(" bold", look);
        Assert.DoesNotContain("\n", look);
    }

    [Fact]
    public async Task APlainScreenHasNothingToReport()
    {
        using var session = new TerminalSession(new VT100Emulator(80, 24), "Look");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.SimulateReceive(Encoding.ASCII.GetBytes("just text"));
        await session.FlushAsync();

        Assert.Equal("", await ReadLook(session));
    }

    [Fact]
    public async Task WithoutTheOptionReadScreenIsUnchanged()
    {
        using var session = new TerminalSession(new VT100Emulator(80, 24), "Look");
        CommandResult result = await new ReadScreenCommand().ExecuteAsync(session, new CommandArgs(),
            TestContext.Current.CancellationToken);
        Assert.DoesNotContain("[look]", result.Output);
    }

    [Fact]
    public async Task A3270SaysWhichCellsAreProtectedAndWhichAreInput()
    {
        using var session = new TerminalSession(new Ibm3270Emulator(), "Look");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.SimulateReceive(FieldScreen);
        await session.FlushAsync();

        string look = await ReadLook(session);

        // The protected field is its attribute position and NAME, columns 1 to 5; the input field
        // starts at its own attribute, column 6, and runs on to the end of the screen.
        // The colours are the 3270 base colours the renderer paints: protected normal blue,
        // unprotected normal green. Row 25 is the status line, outside the field buffer, so it is
        // neither protected nor input.
        string[] lines = look.Split('\n');
        Assert.Equal("row 1 col 1-5: #1E90FF on #001911 protected", lines[0]);
        Assert.Equal("row 1 col 6-80: #32CD32 on #001911 input", lines[1]);
        Assert.Equal("row 24 col 1-80: #32CD32 on #001911 input", lines[24]);
        for (int i = 1; i < lines.Length; i++)
        {
            Assert.DoesNotContain("protected", lines[i]);
        }
        for (int i = 25; i < lines.Length; i++)
        {
            Assert.StartsWith("row 25 ", lines[i]);
            Assert.DoesNotContain("input", lines[i]);
        }
    }
}
