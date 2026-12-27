//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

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
/// CUT: the rectangle's text comes back and only the cells of input fields are blanked, as x3270's
/// Cut does (PLAN.md Q5a, 27 December 2026).
/// </summary>
public sealed class CutCommandTests
{
    // EW, WCC restore; a protected "NAME" field (attribute in column 1, NAME in 2-5), an input
    // field (attribute in column 6) holding "HERC01" in columns 7-12, then a protected field from
    // column 13 holding "XY".
    private static readonly byte[] Screen =
    {
        Command3270.EraseWrite, 0x02,
        Order3270.StartField, 0x60, 0xD5, 0xC1, 0xD4, 0xC5,
        Order3270.StartField, 0x40, 0xC8, 0xC5, 0xD9, 0xC3, 0xF0, 0xF1,
        Order3270.StartField, 0x60, 0xE7, 0xE8,
    };

    private static async Task<(TerminalSession Session, InMemoryConnection Connection)> OpenAsync()
    {
        var session = new TerminalSession(new Ibm3270Emulator(), "Cut");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.SimulateReceive(Screen);
        await session.FlushAsync();
        return (session, connection);
    }

    private static async Task<string> Row1(TerminalSession session)
    {
        CommandResult screen = await new ReadScreenCommand().ExecuteAsync(session, new CommandArgs(), TestContext.Current.CancellationToken);
        return (screen.Output ?? "").Split('\n')[0];
    }

    [Fact]
    public async Task TheTextComesBackAndOnlyTheInputCellsAreBlanked()
    {
        (TerminalSession session, _) = await OpenAsync();
        using (session)
        {
            Assert.StartsWith(" NAME HERC01 XY", await Row1(session));

            // Columns 3 to 15: "AME", the input field's attribute, "HERC01", the next attribute, "XY".
            CommandResult cut = await new CutCommand().ExecuteAsync(session,
                new CommandArgs().Set("top", "1").Set("left", "3").Set("bottom", "1").Set("right", "15"),
                TestContext.Current.CancellationToken);
            Assert.True(cut.Success, cut.Error);
            Assert.Equal("AME HERC01 XY\n[6 cells blanked]", cut.Output);

            // NAME and XY are protected and stay; HERC01 is blanked.
            Assert.StartsWith(" NAME        XY", await Row1(session));
        }
    }

    [Fact]
    public async Task AScreenThatIsNotA3270AndARectangleOffTheScreenAreRefused()
    {
        using (var vt = new TerminalSession(new VT100Emulator(80, 24), "Vt"))
        {
            CommandResult offA3270 = await new CutCommand().ExecuteAsync(vt,
                new CommandArgs().Set("top", "1").Set("left", "1").Set("bottom", "1").Set("right", "1"), TestContext.Current.CancellationToken);
            Assert.False(offA3270.Success);
            Assert.StartsWith("CUT: only an IBM 3270 tab can cut", offA3270.Error);
        }

        (TerminalSession session, _) = await OpenAsync();
        using (session)
        {
            CommandResult off = await new CutCommand().ExecuteAsync(session,
                new CommandArgs().Set("top", "1").Set("left", "70").Set("bottom", "1").Set("right", "81"), TestContext.Current.CancellationToken);
            Assert.False(off.Success);
            Assert.Contains("are not a rectangle on the", off.Error);
        }
    }
}
