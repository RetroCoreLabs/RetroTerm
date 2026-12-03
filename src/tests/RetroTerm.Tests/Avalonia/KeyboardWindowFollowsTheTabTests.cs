//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Input.Keyboards;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Views;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// One keyboard window for every terminal: it shows the keyboard of the active tab's terminal,
    /// stays open across tab changes, and remembers the IBM keyboard chosen (Ronny, 22 November 2026).
    /// </summary>
    [Collection("Avalonia")]
    public class KeyboardWindowFollowsTheTabTests
    {
        [AvaloniaFact]
        public void A3270TabShowsTheIbmKeyboardAndATdvTabTheTdvPanel()
        {
            var window = new VirtualKeyboardWindow();
            var tdvPanel = window.FindControl<VirtualKeyboardPanel>("VirtualKeyboard")!;

            window.ShowKeyboardsFor(new Ibm3270Emulator().OnScreenKeyboards, isTdv: false);
            Assert.True(window.ShowsDescribedKeyboard);
            Assert.False(tdvPanel.IsVisible);
            Assert.Equal("IBM3278", window.CurrentDescribedKeyboard!.Id);
            Assert.Equal(SizeToContent.WidthAndHeight, window.SizeToContent);

            window.ShowKeyboardsFor(null, isTdv: true);
            Assert.False(window.ShowsDescribedKeyboard);
            Assert.True(tdvPanel.IsVisible);
            Assert.Null(window.CurrentDescribedKeyboard);
        }

        /// <summary>
        /// Through the real main window (Ronny, 3 December 2026): bringing a TDV tab to the front
        /// shows the TDV panel, a 3270 tab the IBM keyboard, and a terminal with no keyboard
        /// drawing (a VT100) the sentence "No keyboard for this terminal type" instead of the TDV
        /// panel it used to get. A key pressed on the IBM keyboard goes to the 3270 tab in front.
        /// </summary>
        [AvaloniaFact]
        public async Task SwitchingTabsSwitchesTheKeyboardAndAPressGoesToTheFrontTab()
        {
            var main = new RetroTerm.Desktop.MainWindow();
            main.Show();
            try
            {
                TabSession tdv = main.AddTabForTesting("d100", "TDV2200");
                TabSession ibm = main.AddTabForTesting("tk5", "IBM-3278-2");
                TabSession vt = main.AddTabForTesting("vax", "VT100");
                var connection = new InMemoryConnection();
                await ibm.Session.ConnectAsync(connection, TestContext.Current.CancellationToken);
                connection.SimulateReceive(new byte[]
                {
                    Command3270.EraseWrite, 0x02, Order3270.StartField, 0x40, Order3270.InsertCursor,
                });
                await ibm.Session.FlushAsync();
                connection.ClearSentData();

                VirtualKeyboardWindow keyboard = main.ToggleVirtualKeyboardForTesting();

                main.SelectTabForTesting(tdv);
                Assert.True(keyboard.ShowsTdvKeyboard, "a TDV tab does not show the TDV panel");
                Assert.False(keyboard.ShowsNoKeyboard);

                main.SelectTabForTesting(vt);
                Assert.True(keyboard.ShowsNoKeyboard, "a VT100 tab does not say there is no keyboard");
                Assert.False(keyboard.ShowsTdvKeyboard, "a VT100 tab shows the TDV panel");
                Assert.False(keyboard.ShowsDescribedKeyboard);

                main.SelectTabForTesting(ibm);
                Assert.True(keyboard.ShowsDescribedKeyboard, "a 3270 tab does not show the IBM keyboard");
                Assert.False(keyboard.ShowsNoKeyboard);

                // Enter on the IBM keyboard reaches the 3270 tab's host as an Enter record.
                var view = keyboard.FindControl<DescribedKeyboardView>("DescribedKeyboard")!;
                KeyCap? enter = null;
                for (int i = 0; i < view.Description!.Keys.Count && enter == null; i++)
                {
                    KeyCap cap = view.Description.Keys[i];
                    if (cap.Latch == KeyLatch.None && cap.ResolvePress(false, false, out string? name, out _) && name == "ENTER") enter = cap;
                }

                Assert.NotNull(enter);
                view.Press(enter!);
                await ibm.Session.FlushAsync();
                var sent = connection.GetSentData();
                Assert.Single(sent);
                Assert.Equal(Aid.Enter, sent[0][0]);
            }
            finally
            {
                main.Close();
            }
        }

        [AvaloniaFact]
        public void TheChosenIbmKeyboardIsKeptAcrossTabChanges()
        {
            var window = new VirtualKeyboardWindow();
            var choice = window.FindControl<ComboBox>("DescribedChoice")!;
            var keyboards = new Ibm3270Emulator().OnScreenKeyboards;

            window.ShowKeyboardsFor(keyboards, isTdv: false);
            choice.SelectedIndex = 1;
            Assert.Equal("KB3270PLUS", window.CurrentDescribedKeyboard!.Id);

            // To a TDV tab and back to a (different) 3270 tab.
            window.ShowKeyboardsFor(null, isTdv: true);
            window.ShowKeyboardsFor(new Ibm3270Emulator().OnScreenKeyboards, isTdv: false);
            Assert.Equal("KB3270PLUS", window.CurrentDescribedKeyboard!.Id);

            // Put it back so other tests start from the 3278.
            choice.SelectedIndex = 0;
        }

        [AvaloniaFact]
        public async Task AnOnScreenEnterReachesTheHostAsARecord()
        {
            var emulator = new Ibm3270Emulator();
            var session = new TerminalSession(emulator, "Test");
            var connection = new InMemoryConnection();
            await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
            connection.SimulateReceive(new byte[]
            {
                Command3270.EraseWrite, 0x02, Order3270.StartField, 0x40, Order3270.InsertCursor,
            });
            await session.FlushAsync();
            connection.ClearSentData();

            Assert.Null(OnScreenKeyPress.Deliver(emulator, "IBM", null, "x"));
            Assert.Null(OnScreenKeyPress.Deliver(emulator, "IBM", "ENTER", null));
            await session.FlushAsync();

            var sent = connection.GetSentData();
            Assert.Single(sent);
            Assert.Equal(Aid.Enter, sent[0][0]);
        }

        [AvaloniaFact]
        public void APressForAnotherFamilyIsRefusedWithAReasonAndBackspaceIsDelivered()
        {
            string? wrongFamily = OnScreenKeyPress.Deliver(new TDV2200Emulator(80, 24), "IBM", "ENTER", null);
            // Backspace was the last key not built; it erases left since 23 November 2026.
            string? backspace = OnScreenKeyPress.Deliver(new Ibm3270Emulator(), "IBM", "BACKSPACE", null);

            Assert.Contains("not a key of this tab", wrongFamily);
            Assert.Null(backspace);
        }
    }
}
