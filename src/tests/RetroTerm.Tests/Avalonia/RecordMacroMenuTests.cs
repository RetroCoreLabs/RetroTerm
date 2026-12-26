//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using RetroTerm.Core.Commands;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The Record Keys as Script menu item (PLAN.md Q5a, 26 December 2026): its text follows the MACRO state of
/// the tab in front, and only a 3270 tab can use it. The test never stops a recording, because
/// stopping saves into the user's script library.
/// </summary>
[Collection("Avalonia")]
public sealed class RecordMacroMenuTests
{
    [AvaloniaFact]
    public async Task TheItemSaysStopWhileThe3270TabRecordsAndIsOffOnAVtTab()
    {
        var main = new MainWindow();
        try
        {
            TabSession vt = main.AddTabForTesting("vt");
            TabSession tk5 = main.AddTabForTesting("tk5", "IBM-3278-2");
            Assert.Same(tk5, main.ActiveTabForTesting);
            MenuItem item = main.FindControl<MenuItem>("RecordMacroMenuItem")!;

            await main.RefreshRecordMacroItemAsync();
            Assert.True(item.IsEnabled);
            Assert.Equal(MainWindow.RecordMacroHeader, item.Header);

            CommandResult start = await main.RunSessionCommandAsync(tk5, "MACRO", "action", "start");
            Assert.False(start.Success, "start without a name must be refused");
            start = await main.CommandRegistryForTesting.ExecuteAsync("MACRO", tk5.Session,
                new CommandArgs().Set("action", "start").Set("name", "RecordMacroMenuTests-never-saved").Set("replace", "true"));
            Assert.True(start.Success, start.Error);
            await main.RefreshRecordMacroItemAsync();
            Assert.Equal(MainWindow.StopMacroHeader, item.Header);

            main.SelectTabForTesting(vt);
            await main.RefreshRecordMacroItemAsync();
            Assert.False(item.IsEnabled);
            Assert.Equal(MainWindow.RecordMacroHeader, item.Header);
        }
        finally
        {
            main.Close();
        }
    }
}
