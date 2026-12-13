//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;

using Xunit;

namespace RetroTerm.Tests.Configuration;

/// <summary>
/// The printer setup (Ronny, 13 December 2026): which saved connections are printers that
/// connect out, whether each is on, and its status.
/// </summary>
public class PrinterConnectionsTests
{
    private static HostConfiguration Make(string protocol, string terminal, bool? on = null)
        => new HostConfiguration { Name = protocol + " " + terminal, Protocol = protocol, EmulatorType = terminal, PrinterEnabled = on };

    [Fact]
    public void LinePrintersAnd3287sArePrintersAndNothingElseIs()
    {
        var all = new List<HostConfiguration>
        {
            Make("LinePrinter", ConnectionFactory.LinePrinterTerminal),
            Make("TN3270", ConnectionFactory.Ibm3287),
            Make("TN3270", "IBM-3278-2"),
            Make("Telnet", "VT100"),
        };

        List<HostConfiguration> printers = PrinterConnections.Printers(all);
        Assert.Equal(2, printers.Count);
        Assert.Same(all[0], printers[0]);
        Assert.Same(all[1], printers[1]);
    }

    [Fact]
    public void APrinterIsOffUntilSwitchedOn()
    {
        Assert.False(PrinterConnections.IsOn(Make("LinePrinter", ConnectionFactory.LinePrinterTerminal)));
        Assert.True(PrinterConnections.IsOn(Make("LinePrinter", ConnectionFactory.LinePrinterTerminal, true)));
        Assert.False(PrinterConnections.IsOn(Make("Telnet", "VT100", true)), "a terminal is never a printer that is on");
    }

    [Fact]
    public void TheStatusIsOffOrTryingUntilSetAndChangesAreAnnounced()
    {
        var board = new PrinterConnections();
        HostConfiguration off = Make("LinePrinter", ConnectionFactory.LinePrinterTerminal);
        HostConfiguration on = Make("TN3270", ConnectionFactory.Ibm3287, true);
        Assert.Equal(PrinterState.Off, board.StatusOf(off).State);
        Assert.Equal(PrinterState.Trying, board.StatusOf(on).State);

        var changed = new List<string>();
        board.StatusChanged += id => changed.Add(id);
        board.SetStatus(on.Id, new PrinterStatus(PrinterState.Failed, "connection refused"));
        board.SetStatus(on.Id, new PrinterStatus(PrinterState.Failed, "connection refused"));
        Assert.Equal(new PrinterStatus(PrinterState.Failed, "connection refused"), board.StatusOf(on));
        Assert.Single(changed);
    }

    [Fact]
    public void SwitchedOnSurvivesACopy()
    {
        HostConfiguration on = Make("LinePrinter", ConnectionFactory.LinePrinterTerminal, true);
        Assert.True(on.Clone().PrinterEnabled);
    }
}
