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
}
