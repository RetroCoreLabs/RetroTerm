//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols.WebSocket.Gateway;
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;
using RetroTerm.Core.Transfer;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Printing;
using RetroTerm.Desktop.Views;
using RetroTerm.Tests.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// UI style guide section 8: every window has a minimum size at which no control is cut off. Until
/// 2 December 2026 the main window, the log, the protocol monitor, gateway debug, the keyboard
/// reference, the pop-out terminal and several code-built windows could be dragged down until
/// their buttons left the window.
///
/// The check: every window that can be resized declares a minimum width and height (a window
/// that sizes its own height to its content needs only the width), and shown at that minimum,
/// every button, text box and drop-down that is not inside something that scrolls lies wholly
/// inside the window. A window that cannot be resized is the size it is;
/// WindowContentFitsTests checks that one.
/// </summary>
[Collection("Avalonia")]
public sealed class WindowMinimumSizeTests
{
    private readonly ITestOutputHelper _output;

    public WindowMinimumSizeTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [AvaloniaFact]
    public async Task EveryWindowHasAMinimumSizeThatCutsNothingOff()
    {
        var faults = new List<string>();
        string temp = Path.Combine(Path.GetTempPath(), "RetroTermMinSize-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            Check(new MainWindow(), "Main window", faults);
            Check(new KermitDebugWindow(), "Kermit Debug", faults);
            Check(new LogViewerWindow(), "Log", faults);
            Check(new ManageConnectionsWindow(new ConfigurationManager(Path.Combine(temp, "c.json"))), "Manage Connections", faults);
            Check(SettingsTabHost.MainWindowWithSettings(), "Main window with the Settings tab", faults);
            Check(new ProtocolMonitorWindow(), "Protocol Monitor", faults);
            Check(new QuickConnectWindow(new ConfigurationManager(Path.Combine(temp, "q.json"))), "Quick Connect", faults);
            Check(new OpcomDebugWindow(), "OPCOM Debug", faults);
            Check(new KeyboardReferenceWindow(), "Keyboard Reference", faults);
            Check(new ProgrammableKeysDialog(), "Programmable Keys", faults);
            Check(new TerminalPopoutWindow(), "Terminal pop-out", faults);
            Check(new VirtualKeyboardWindow(), "Virtual Keyboard", faults);
            Check(new AutoReplyWindow(), "Auto Replies", faults);
            // The replace question is RetroFrame's pop-up since 3 December 2026, not a window of ours.
            Check(new HostFileTransferDialog(true), "Host File Transfer", faults);
            Check(new HostFileViewWindow("A.B.C", "text"), "Host File View", faults);
            Check(new McpLogWindow(null), "MCP Log", faults);
            Check(new ColourSchemeEditorWindow(), "Colour Schemes", faults);
            Check(new Ibm3270KeyMapEditorWindow(), "3270 Key Map", faults);
            Check(new AllTabsWindow(Array.Empty<TabSession>(), null, _ => { }), "All Tabs", faults);
            Check(new PrintedFilesWindow(temp, new NoActions()), "Printed Files", faults);
            Check(new PrintedPdfWindow(Path.Combine(temp, "x.pdf"), new NoActions()), "Printed PDF", faults);
            Check(new PrintPreviewWindow("x.pdf", null, () => Task.CompletedTask), "Print Preview", faults);

            var registry = new CommandRegistry();
            BuiltinCommands.RegisterAll(registry);
            var library = new ScriptLibrary(temp);
            Check(new ScriptEditorWindow(library, registry, () => null, () => Array.Empty<TerminalSession>()), "Script Editor", faults);
            Check(new ScriptConsoleWindow(() => null, () => Array.Empty<TerminalSession>(), registry, library), "Script Console", faults);

            using (var listener = new GatewayListener())
            {
                Check(new GatewayDebugWindow(listener), "Gateway Debug", faults);
                Check(new GatewayStatisticsWindow(listener), "Gateway Statistics", faults);
                Check(new GatewayDiskConfigWindow(listener, new GatewayDiskSettings()), "Gateway Disk Images", faults);
            }

            var session = new TerminalSession(EmulatorFactory.CreateEmulator("VT100", 80, 24, 100), "min size");
            Check(new FileTransferProgressWindow(session, TransferDirection.Send), "File Transfer", faults);

            var (host, _, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            Check(new HostFilesWindow(host, "TK5"), "IBM Host Files", faults);
        }
        finally
        {
            Directory.Delete(temp, true);
        }

        Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));
    }

    private void Check(Window window, string name, List<string> faults)
    {
        try
        {
            if (!window.CanResize)
            {
                _output.WriteLine(name + ": fixed size");
                return;
            }

            SizeToContent sizing = window.SizeToContent;
            bool autoHeight = sizing == SizeToContent.Height || sizing == SizeToContent.WidthAndHeight;
            bool autoWidth = sizing == SizeToContent.Width || sizing == SizeToContent.WidthAndHeight;
            if (!autoWidth && !(window.MinWidth > 0))
                faults.Add(name + " has no minimum width");
            if (!autoHeight && !(window.MinHeight > 0))
                faults.Add(name + " has no minimum height");
            _output.WriteLine(name + ": minimum " + window.MinWidth + " x " + window.MinHeight);

            if (!autoWidth && window.MinWidth > 0)
                window.Width = window.MinWidth;
            if (!autoHeight && window.MinHeight > 0)
                window.Height = window.MinHeight;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            // The picture to LOOK at: the window at its minimum size.
            using (RenderedScreenshot.CaptureWindow(window, "min-size-" + name.Replace(' ', '-').ToLowerInvariant(), saveZoom: 1))
            {
            }

            Size client = window.ClientSize;
            var controls = new List<Control>();
            Collect(window, controls);
            for (int i = 0; i < controls.Count; i++)
            {
                Control c = controls[i];
                if (!c.IsEffectivelyVisible || c.Bounds.Width <= 0 || c.Bounds.Height <= 0 || InsideScroll(c))
                    continue;

                Point? at = c.TranslatePoint(new Point(0, 0), window);
                if (at == null)
                    continue;

                // One pixel for rounding of fractional layout positions.
                double right = at.Value.X + c.Bounds.Width;
                double bottom = at.Value.Y + c.Bounds.Height;
                if (at.Value.X < -1 || at.Value.Y < -1 || right > client.Width + 1 || bottom > client.Height + 1)
                {
                    faults.Add(name + " at " + client.Width + " x " + client.Height + " cuts off "
                        + c.GetType().Name + " " + (c.Name ?? Describe(c)) + " (" + at.Value.X.ToString("F0") + "," + at.Value.Y.ToString("F0")
                        + " to " + right.ToString("F0") + "," + bottom.ToString("F0") + ")");
                }
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static string Describe(Control c)
    {
        return c is ContentControl cc && cc.Content is string s ? "\"" + s + "\"" : "(no name)";
    }

    // Something inside a ScrollViewer can be scrolled to, so it is not cut off.
    private static bool InsideScroll(Control c)
    {
        Visual? v = c.GetVisualParent();
        while (v != null)
        {
            if (v is ScrollViewer || v is ScrollContentPresenter)
                return true;
            v = v.GetVisualParent();
        }

        return false;
    }

    private static void Collect(ILogical node, List<Control> found)
    {
        if (node is Button || node is TextBox || node is ComboBox)
            found.Add((Control)node);

        IAvaloniaReadOnlyList<ILogical> children = node.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
            Collect(children[i], found);
    }

    // Does nothing; the windows only need something to call.
    private sealed class NoActions : IPrintedFileActions
    {
        public void Open(string path)
        {
        }

        public Task PrintAsync(string path) => Task.CompletedTask;

        public void ShowInFolder(string path)
        {
        }
    }
}
