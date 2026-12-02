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
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// UI style guide section 15 (RetroTerm): Log, Protocol Monitor and Printed Files opened a new
/// copy on every click. Clicking the menu item twice must leave one window, brought to the front.
/// </summary>
[Collection("Avalonia")]
public sealed class ToolWindowsOpenOnceTests
{
    [AvaloniaTheory]
    [InlineData("_Log", typeof(LogViewerWindow))]
    [InlineData("Protocol _Monitor", typeof(ProtocolMonitorWindow))]
    [InlineData("Printed Fil_es...", typeof(PrintedFilesWindow))]
    public void ASecondClickShowsTheOpenWindowInsteadOfAnother(string header, System.Type windowType)
    {
        var main = new MainWindow();
        main.Show();
        try
        {
            MenuItem item = FindMenuItem(main, header);
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, CountOwned(main, windowType));

            // Closed, it can be opened again.
            CloseOwned(main, windowType);
            Dispatcher.UIThread.RunJobs();
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, CountOwned(main, windowType));
            CloseOwned(main, windowType);
        }
        finally
        {
            main.Close();
        }
    }

    private static int CountOwned(Window main, System.Type type)
    {
        IReadOnlyList<Window> owned = main.OwnedWindows;
        int n = 0;
        for (int i = 0; i < owned.Count; i++)
        {
            if (type.IsInstanceOfType(owned[i]))
                n++;
        }

        return n;
    }

    private static void CloseOwned(Window main, System.Type type)
    {
        var copy = new List<Window>(main.OwnedWindows);
        for (int i = 0; i < copy.Count; i++)
        {
            if (type.IsInstanceOfType(copy[i]))
                copy[i].Close();
        }
    }

    private static MenuItem FindMenuItem(ILogical node, string header)
    {
        MenuItem? found = Find(node, header);
        Assert.True(found != null, "no menu item called " + header);
        return found!;
    }

    private static MenuItem? Find(ILogical node, string header)
    {
        if (node is MenuItem m && m.Header as string == header)
            return m;

        IAvaloniaReadOnlyList<ILogical> children = node.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
        {
            MenuItem? hit = Find(children[i], header);
            if (hit != null)
                return hit;
        }

        return null;
    }
}
