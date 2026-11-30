//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Layout;
using RetroTerm.Core.Terminal.Input;

namespace RetroTerm.Desktop.Controls;

/// <summary>
/// The special-keys bar between the tab strip and the screen (Ronny, 30 November 2026): one button
/// per key the tab's terminal has and a PC keyboard does not - PF1 to PF24 and PA1 on a 3270,
/// HJELP and ANGRE on a TDV, PF1 to PF4 on a VT.
/// </summary>
/// <remarks>
/// <para>
/// The bar holds no key knowledge. The terminal lists its keys through ISpecialKeysTerminal, and a
/// click only raises KeyPressed with the key's full SENDKEY name; the main window hands that name
/// to the SENDKEY command, the same command a script and an MCP call run, so a button can never
/// send something different from SENDKEY with the same name.
/// </para>
/// <para>
/// The buttons sit in a WrapPanel, so on a narrow window they flow onto a second row instead of
/// being cut off. The buttons cannot take keyboard focus (DarkTheme Button.SpecialKey), so a
/// click leaves the focus on the terminal and typing goes on where it was.
/// </para>
/// </remarks>
public sealed class SpecialKeysBar : Border
{
    private readonly WrapPanel _panel = new() { Orientation = Orientation.Horizontal };

    private IReadOnlyList<SpecialKey> _keys = Array.Empty<SpecialKey>();

    /// <summary>
    /// Creates an empty bar; ShowKeysOf fills it.
    /// </summary>
    public SpecialKeysBar()
    {
        Classes.Add("SpecialKeysBar");
        Child = _panel;
    }

    /// <summary>
    /// Raised on the UI thread when a button is clicked, with the key's full name (IBM.PA1).
    /// </summary>
    public event Action<string>? KeyPressed;

    /// <summary>
    /// Gets the keys the bar shows now, in order.
    /// </summary>
    public IReadOnlyList<SpecialKey> Keys => _keys;

    /// <summary>
    /// Gets the panel the buttons sit in, for the tests.
    /// </summary>
    internal WrapPanel ButtonPanel => _panel;

    /// <summary>
    /// Shows the keys of a terminal, or no buttons at all when the terminal declares none.
    /// </summary>
    /// <param name="terminal">
    /// The tab's terminal, or null when there is no tab.
    /// </param>
    public void ShowKeysOf(object? terminal)
    {
        _keys = terminal is ISpecialKeysTerminal special ? special.SpecialKeys : Array.Empty<SpecialKey>();
        _panel.Children.Clear();
        for (int i = 0; i < _keys.Count; i++)
        {
            string name = _keys[i].KeyName;
            var button = new Button
            {
                Content = _keys[i].Label,
                Name = "SpecialKey_" + name,
            };
            button.Classes.Add("SpecialKey");
            button.Tag = _keys[i].SendsBreak;
            ToolTip.SetTip(button, name);
            button.Click += (_, _) => KeyPressed?.Invoke(name);
            _panel.Children.Add(button);
        }
    }

    /// <summary>
    /// Greys out, or brings back, every key that sends a break (VT.BREAK): it works only on a
    /// connection that can carry a break (telnet), not on SSH or a raw socket.
    /// </summary>
    /// <param name="available">
    /// True when the tab's connection can carry a break.
    /// </param>
    public void SetBreakAvailable(bool available)
    {
        for (int i = 0; i < _panel.Children.Count; i++)
        {
            if (_panel.Children[i] is Button b && b.Tag is bool sendsBreak && sendsBreak)
            {
                b.IsEnabled = available;
            }
        }
    }

    /// <summary>
    /// Clicks the button for a key, as a person would, for the tests.
    /// </summary>
    /// <param name="keyName">
    /// The full key name (IBM.PA1).
    /// </param>
    /// <returns>
    /// True when the bar has that button.
    /// </returns>
    internal bool ClickForTesting(string keyName)
    {
        for (int i = 0; i < _panel.Children.Count; i++)
        {
            if (_panel.Children[i] is Button b && b.Name == "SpecialKey_" + keyName)
            {
                b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                return true;
            }
        }

        return false;
    }
}
