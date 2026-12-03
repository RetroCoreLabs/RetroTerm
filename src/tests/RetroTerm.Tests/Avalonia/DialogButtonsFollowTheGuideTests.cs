//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols.WebSocket.Gateway;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// UI style guide section 6: Enter does the main action and Esc cancels in every dialog, and the
/// buttons stand in the Windows order, main action first. These three dialogs had neither key.
/// </summary>
[Collection("Avalonia")]
public sealed class DialogButtonsFollowTheGuideTests
{
    /// <summary>
    /// The connections window: Connect, Save, Cancel from the left; Enter is Connect, Esc is Cancel.
    /// </summary>
    [AvaloniaFact]
    public void TheConnectionsWindowHasEnterEscAndTheWindowsOrder()
    {
        // A configuration file of its own in %TEMP%, never the user's real one.
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermDialogButtons-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var window = new ManageConnectionsWindow(new ConfigurationManager(path));
            Button connect = window.FindControl<Button>("ConnectBtn")!;
            Button save = window.FindControl<Button>("SaveBtn")!;
            Button cancel = window.FindControl<Button>("CancelBtn")!;
            Assert.True(connect.IsDefault, "Enter does not press Connect");
            Assert.True(cancel.IsCancel, "Esc does not press Cancel");

            var row = Assert.IsType<StackPanel>(connect.Parent);
            Assert.Equal(0, row.Children.IndexOf(connect));
            Assert.Equal(1, row.Children.IndexOf(save));
            Assert.Equal(2, row.Children.IndexOf(cancel));
        }
        finally
        {
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
        }
    }

    /// <summary>
    /// The gateway disc window: Save then Cancel; Enter is Save, Esc is Cancel.
    /// </summary>
    [AvaloniaFact]
    public void TheGatewayDiscWindowHasEnterAndEsc()
    {
        using var listener = new GatewayListener();
        var window = new GatewayDiskConfigWindow(listener, new GatewayDiskSettings());
        AssertDefaultAndCancel(window, "Save", "Cancel");
    }

    /// <summary>
    /// The Settings tab: Save then Cancel, side by side in that order; Enter is Save, Esc is
    /// Cancel. Until 2 December 2026 Preferences was a window with only Close.
    /// </summary>
    [AvaloniaFact]
    public void TheSettingsTabHasSaveThenCancel()
    {
        var view = new PreferencesView();
        // RetroFrame's SettingsTab draws them (SettingsSave, SettingsCancel).
        Button save = view.PartForTesting<Button>("SettingsSave")!;
        Button cancel = view.PartForTesting<Button>("SettingsCancel")!;
        Assert.Equal("Save", save.Content as string);
        Assert.Equal("Cancel", cancel.Content as string);
        Assert.True(save.IsDefault);
        Assert.False(save.IsCancel);
        Assert.True(cancel.IsCancel);
        Assert.False(cancel.IsDefault);
        var row = Assert.IsType<StackPanel>(save.Parent);
        Assert.Equal(0, row.Children.IndexOf(save));
        Assert.Equal(1, row.Children.IndexOf(cancel));
        Assert.Equal(global::Avalonia.Layout.HorizontalAlignment.Right, row.HorizontalAlignment);
    }

    /// <summary>
    /// The two print dialogs put Cancel first and the main button last until 2 December 2026.
    /// </summary>
    [AvaloniaFact]
    public void ThePrintDialogsPutTheMainButtonFirst()
    {
        var preview = new PrintPreviewWindow("x.pdf", null, () => System.Threading.Tasks.Task.CompletedTask);
        AssertRow(preview, "PrintButton", "CancelButton");

        var printed = new PrintedPdfWindow(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "x.pdf"), new NoActions());
        AssertRow(printed, "OpenButton", "PreviewButton", "PrintButton", "CancelButton");
    }

    private static void AssertRow(Window window, params string[] names)
    {
        Button first = window.FindControl<Button>(names[0])!;
        Assert.NotNull(first);
        var row = Assert.IsType<StackPanel>(first.Parent);
        for (int i = 0; i < names.Length; i++)
        {
            Assert.Equal(i, row.Children.IndexOf(window.FindControl<Button>(names[i])!));
        }
    }

    // Does nothing; the test only looks at the buttons.
    private sealed class NoActions : RetroTerm.Desktop.Printing.IPrintedFileActions
    {
        public void Open(string path)
        {
        }

        public System.Threading.Tasks.Task PrintAsync(string path) => System.Threading.Tasks.Task.CompletedTask;

        public void ShowInFolder(string path)
        {
        }
    }

    private static void AssertDefaultAndCancel(Window window, string defaultText, string cancelText)
    {
        var buttons = new List<Button>();
        Collect(window, buttons);
        Button? isDefault = null;
        Button? isCancel = null;
        for (int i = 0; i < buttons.Count; i++)
        {
            if (buttons[i].IsDefault)
            {
                Assert.Null(isDefault);
                isDefault = buttons[i];
            }

            if (buttons[i].IsCancel)
            {
                Assert.Null(isCancel);
                isCancel = buttons[i];
            }
        }

        Assert.NotNull(isDefault);
        Assert.NotNull(isCancel);
        Assert.Equal(defaultText, isDefault!.Content as string);
        Assert.Equal(cancelText, isCancel!.Content as string);
    }

    private static void Collect(ILogical node, List<Button> found)
    {
        if (node is Button b)
        {
            found.Add(b);
        }

        IAvaloniaReadOnlyList<ILogical> children = node.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
        {
            Collect(children[i], found);
        }
    }
}
