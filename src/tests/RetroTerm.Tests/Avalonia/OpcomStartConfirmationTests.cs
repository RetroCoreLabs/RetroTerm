//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Desktop.Views;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The OPCOM Start button asks before it acts.
///
/// Ronny's instruction, 6 September 2026: on a real ND there is no way back from Start
/// over the wire. Once the CPU is running he has to walk to the machine and reset it by
/// hand. Every other button in the OPCOM window is recoverable; this one is not, so it is
/// the only one that asks.
///
/// The address is part of the question on purpose. Starting from the wrong address is as
/// damaging as not meaning to start at all, and a confirmation that does not say what it
/// is about trains people to click through it.
/// </summary>
[Collection("Avalonia")]
public class OpcomStartConfirmationTests
{
    [AvaloniaFact]
    public void TheQuestionNamesTheOctalAddressTheMachineWouldStartFrom()
    {
        DialogRequest request = OpcomDebugWindow.BuildStartConfirmationRequest(0x0204);

        // 0x0204 is 001004 octal. The address must appear as OPCOM would show it.
        Assert.Contains("001004", request.Heading);
        Assert.Contains("start the machine", request.Heading);
    }

    [AvaloniaFact]
    public void AddressZeroIsStillShownInFullRatherThanLeftOut()
    {
        Assert.Contains("000000", OpcomDebugWindow.BuildStartConfirmationRequest(0).Heading);
    }

    // Cancel is the safe answer, so it must be the one Enter and Escape both pick; Start must
    // not be the default: nobody should start a machine by pressing Enter on a question they
    // have not read. Since 3 December 2026 the question is RetroFrame's pop-up.
    [AvaloniaFact]
    public async Task EnterAndEscapePressCancelAndOnlyStartConfirms()
    {
        DialogRequest request = OpcomDebugWindow.BuildStartConfirmationRequest(0);
        Assert.Equal(new[] { "Start" }, request.Buttons);
        Assert.Equal("Cancel", request.Cancel);
        Assert.Equal("Cancel", request.EnterButton);
        Assert.True(request.Danger, "Start is not a danger button");

        var owner = new Window { Width = 600, Height = 400 };
        owner.Show();
        try
        {
            Task<string?> answer = Dialogs.AskAsync(owner, request);
            Dispatcher.UIThread.RunJobs();
            DialogWindow pop = Dialogs.Open[Dialogs.Open.Count - 1];
            Button cancel = FindButton(pop, "Dialog_Cancel");
            Button start = FindButton(pop, "Dialog_Start");
            Assert.True(cancel.IsDefault, "Enter does not choose Cancel");
            Assert.True(cancel.IsCancel, "Escape does not choose Cancel");
            Assert.False(start.IsDefault, "Enter would start the machine");
            Assert.True(pop.Press("Start"));
            Assert.Equal("Start", await answer);
        }
        finally
        {
            owner.Close();
        }
    }

    /// <summary>
    /// The breakpoint button warns too, because setting a breakpoint RUNS the CPU.
    /// Measured on a real ND-120/CX on 6 September 2026: "4." was echoed and then a second
    /// full stop came back a second and a half later, the machine having executed its way
    /// round to address 4. The name says "set"; the machine hears "run until".
    /// </summary>
    [AvaloniaFact]
    public void TheBreakpointWarningSaysTheMachineWillRun()
    {
        DialogRequest request = OpcomDebugWindow.BuildStartConfirmationRequest(0x0204, forBreakpoint: true);

        Assert.Contains("001004", request.Heading);
        Assert.Contains("run the machine", request.Heading);
        Assert.Equal(new[] { "Run" }, request.Buttons);
        Assert.Equal("Cancel", request.EnterButton);
    }

    [AvaloniaFact]
    public void TheBreakpointWarningIsWordedDifferentlyFromTheStartOne()
    {
        string breakpoint = OpcomDebugWindow.BuildStartConfirmationRequest(0, forBreakpoint: true).Heading;
        string start = OpcomDebugWindow.BuildStartConfirmationRequest(0).Heading;

        Assert.NotEqual(start, breakpoint);
        // The start wording must not claim the machine merely runs to somewhere, and the
        // breakpoint wording must not promise it stops only where you asked.
        Assert.Contains("start the machine", start);
    }

    private static Button FindButton(Window dialog, string name)
    {
        foreach (var child in dialog.GetLogicalDescendants())
        {
            if (child is Button b && b.Name == name) return b;
        }

        throw new System.InvalidOperationException("the dialog has no button called " + name);
    }
}
