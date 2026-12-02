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

using RetroTerm.Desktop;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// UI style guide section 12: menus have Alt-letter access keys and show real shortcuts, not
/// shortcut text typed into the label. Until 2 December 2026 the main menu had no access keys
/// and labels such as "New Tab                   Ctrl+T".
/// </summary>
[Collection("Avalonia")]
public sealed class MenuAccessKeysTests
{
    [AvaloniaFact]
    public void EveryMenuItemHasAnAccessKeyUniqueInItsMenu()
    {
        var main = new MainWindow();
        try
        {
            Menu menu = FindMenu(main)!;
            Assert.NotNull(menu);
            int checkedItems = CheckLevel(menu.Items, "the menu bar");
            Assert.True(checkedItems > 40, "checked only " + checkedItems + " menu items");
        }
        finally
        {
            main.Close();
        }
    }

    // Checks one menu level and everything under it; returns how many items it looked at.
    private static int CheckLevel(ItemCollection items, string where)
    {
        var letters = new HashSet<char>();
        int count = 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is not MenuItem item || item.Header is not string header)
                continue;

            // A disabled placeholder ("(No favorites)") is never chosen, so it needs no key.
            if (!item.IsEnabled && item.ItemCount == 0)
                continue;

            count++;
            Assert.False(header.Contains("Ctrl+", System.StringComparison.Ordinal) || header.Contains("  ", System.StringComparison.Ordinal),
                "\"" + header + "\" in " + where + " has shortcut text typed into its label; use InputGesture");
            int u = header.IndexOf('_');
            Assert.True(u >= 0 && u + 1 < header.Length, "\"" + header + "\" in " + where + " has no access key");
            char key = char.ToUpperInvariant(header[u + 1]);
            Assert.True(letters.Add(key), "\"" + header + "\" in " + where + " repeats the access key " + key);

            // A submenu filled from a list (emulators, fonts, favourites) is a list of names to pick
            // with the arrow keys, not a set of commands; its names get no access keys.
            if (item.ItemsSource == null)
                count += CheckLevel(item.Items, header);
        }

        return count;
    }

    private static Menu? FindMenu(ILogical node)
    {
        if (node is Menu m)
            return m;

        IAvaloniaReadOnlyList<ILogical> children = node.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
        {
            Menu? hit = FindMenu(children[i]);
            if (hit != null)
                return hit;
        }

        return null;
    }
}
