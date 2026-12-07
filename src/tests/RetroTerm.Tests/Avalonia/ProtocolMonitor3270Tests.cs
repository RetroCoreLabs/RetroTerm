//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop.Views;
using RetroTerm.Ibm3270;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The real Protocol Monitor window shows a 3270 record decoded, with its parts on lines under
/// it, names the session it came from, and can show one session alone.
/// </summary>
/// <remarks>
/// <para>
/// In the ProtocolTracer collection, not the Avalonia one: the window switches the static tracer
/// on and reads its buffer, so it must not run beside the tests that reset it.
/// </para>
/// </remarks>
[Collection("ProtocolTracer")]
public sealed class ProtocolMonitor3270Tests : IDisposable
{
    public ProtocolMonitor3270Tests()
    {
        ProtocolTracer.ResetForTesting();
    }

    public void Dispose()
    {
        ProtocolTracer.ResetForTesting();
    }

    private static List<string> Texts(ProtocolMonitorWindow window)
    {
        var texts = new List<string>();
        for (int i = 0; i < window.DecodedRows.Count; i++)
        {
            texts.Add(window.DecodedRows[i].Text);
        }

        return texts;
    }

    private static bool AnyContains(List<string> texts, string part)
    {
        for (int i = 0; i < texts.Count; i++)
        {
            if (texts[i].Contains(part, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    [AvaloniaFact]
    public void A3270RecordIsShownDecodedUnderItsSession()
    {
        var window = new ProtocolMonitorWindow();
        window.Show();
        try
        {
            var emulator = new Ibm3270Emulator();
            var vt = new VT100Emulator(80, 24);
            var tk5 = new ProtocolTraceChannel(() => "TK5", () => emulator);
            var other = new ProtocolTraceChannel(() => "SINTRAN", () => vt);

            // While the window is open the tracer is on, so every session in the tests running
            // beside this one traces into it too (measured 29 November 2026: enough to push these
            // rows out in a full-suite run). The window shows TK5 alone from the start.
            window.ShowSession(tk5.SessionId);

            // Erase/Write, WCC C3, SBA row 1 col 1, IC, SF protected, "HI".
            tk5.TraceIncoming(new byte[] { 0xF5, 0xC3, 0x11, 0x40, 0x40, 0x13, 0x1D, 0x60, 0xC8, 0xC9 });
            other.TraceIncoming(new byte[] { 0x41 });
            Dispatcher.UIThread.RunJobs();

            List<string> texts = Texts(window);
            Assert.True(AnyContains(texts, "[TK5]"), string.Join("\n", texts));
            Assert.True(AnyContains(texts, "Erase/Write"), string.Join("\n", texts));
            Assert.True(AnyContains(texts, "SBA 40 40: address 0 (row 1 col 1)"), string.Join("\n", texts));
            Assert.True(AnyContains(texts, "SF X'60': protected, alphanumeric, normal, MDT off"), string.Join("\n", texts));
            Assert.True(AnyContains(texts, "text \"HI\" (2 chars)"), string.Join("\n", texts));
            Assert.False(AnyContains(texts, "[SINTRAN]"), string.Join("\n", texts));

            // Both sessions are offered in the session list, filtered or not, and choosing TK5
            // there keeps the other one hidden. Looked up by number, because sessions in tests
            // running beside this one are in the list too.
            int tk5Index = -1;
            bool otherOffered = false;
            for (int i = 0; i < window.SessionChoices.Count; i++)
            {
                if (window.SessionChoices[i].Id == tk5.SessionId)
                {
                    tk5Index = i;
                    Assert.Equal("TK5 (#" + tk5.SessionId + ")", window.SessionChoices[i].ToString());
                }

                otherOffered |= window.SessionChoices[i].Id == other.SessionId;
            }

            Assert.True(tk5Index > 0);
            Assert.True(otherOffered);
            ComboBox? filter = window.FindControl<ComboBox>("SessionFilterBox");
            Assert.NotNull(filter);
            filter!.SelectedIndex = tk5Index;
            Dispatcher.UIThread.RunJobs();

            texts = Texts(window);
            Assert.True(AnyContains(texts, "[TK5]"), string.Join("\n", texts));
            Assert.False(AnyContains(texts, "[SINTRAN]"), string.Join("\n", texts));
        }
        finally
        {
            window.Close();
        }
    }

    private static bool PanelShown(ProtocolMonitorWindow window, string name)
    {
        StackPanel? panel = window.FindControl<StackPanel>(name);
        return panel != null && panel.IsVisible;
    }

    [AvaloniaFact]
    public void A3270SessionGetsThe3270FiltersAndNotTheVtOnes()
    {
        var window = new ProtocolMonitorWindow();
        window.Show();
        try
        {
            var emulator = new Ibm3270Emulator();
            var vt = new VT100Emulator(80, 24);
            var tk5 = new ProtocolTraceChannel(() => "TK5", () => emulator);
            var other = new ProtocolTraceChannel(() => "SINTRAN", () => vt);

            // Before anything is traced for it, the window keeps the row it always had.
            window.ShowSession(tk5.SessionId);
            Assert.True(PanelShown(window, "VtFilterPanel"));
            Assert.False(PanelShown(window, "Ibm3270FilterPanel"));

            tk5.TraceIncoming(new byte[] { 0xF5, 0xC3, 0x11, 0x40, 0x40, 0xC8, 0xC9 });
            other.TraceIncoming(new byte[] { 0x41, 0x1B, 0x5B, 0x48 });
            Dispatcher.UIThread.RunJobs();

            // The 3270 session alone: the 3270 filters, and no Text / Ctrl / Esc filters.
            Assert.True(PanelShown(window, "Ibm3270FilterPanel"));
            Assert.False(PanelShown(window, "VtFilterPanel"));

            // The VT session alone: the old filters only.
            window.ShowSession(other.SessionId);
            Assert.True(PanelShown(window, "VtFilterPanel"));
            Assert.False(PanelShown(window, "Ibm3270FilterPanel"));

            // Both together: both rows.
            window.ShowSession(0);
            Assert.True(PanelShown(window, "VtFilterPanel"));
            Assert.True(PanelShown(window, "Ibm3270FilterPanel"));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ARecordShowsEveryByteAndTheParserMessageUnderIt()
    {
        var window = new ProtocolMonitorWindow();
        window.Show();
        try
        {
            var emulator = new Ibm3270Emulator();
            var tk5 = new ProtocolTraceChannel(() => "TK5", () => emulator);
            window.ShowSession(tk5.SessionId);

            // A good record, then one the 3270 model rejects (X'99' is not a command).
            byte[] good = { 0xF5, 0xC3, 0x11, 0x40, 0x40, 0x13, 0x1D, 0x60, 0xC8, 0xC9 };
            tk5.TraceIncoming(good);
            emulator.ProcessData(good);
            byte[] bad = { 0x99, 0xC3 };
            tk5.TraceIncoming(bad);
            emulator.ProcessData(bad);
            Dispatcher.UIThread.RunJobs();

            List<string> texts = Texts(window);
            Assert.True(AnyContains(texts, "0000  F5 C3 11 40 40 13 1D 60 C8 C9"), string.Join("\n", texts));
            Assert.True(AnyContains(texts, "0000  99 C3"), string.Join("\n", texts));
            Assert.True(AnyContains(texts, "PARSER"), string.Join("\n", texts));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheOrdersFilterHidesTheOrderLinesButNotTheText()
    {
        var window = new ProtocolMonitorWindow();
        window.Show();
        try
        {
            var emulator = new Ibm3270Emulator();
            var tk5 = new ProtocolTraceChannel(() => "TK5", () => emulator);
            window.ShowSession(tk5.SessionId);
            tk5.TraceIncoming(new byte[] { 0xF5, 0xC3, 0x11, 0x40, 0x40, 0x13, 0x1D, 0x60, 0xC8, 0xC9 });
            Dispatcher.UIThread.RunJobs();

            CheckBox? orders = window.FindControl<CheckBox>("ShowOrdersCheck");
            Assert.NotNull(orders);
            orders!.IsChecked = false;
            window.ShowSession(tk5.SessionId);
            Dispatcher.UIThread.RunJobs();

            List<string> texts = Texts(window);
            Assert.False(AnyContains(texts, "SBA 40 40"), string.Join("\n", texts));
            Assert.False(AnyContains(texts, "IC: the cursor goes here"), string.Join("\n", texts));
            Assert.False(AnyContains(texts, "SF X'60'"), string.Join("\n", texts));
            Assert.True(AnyContains(texts, "text \"HI\" (2 chars)"), string.Join("\n", texts));
        }
        finally
        {
            window.Close();
        }
    }
}
