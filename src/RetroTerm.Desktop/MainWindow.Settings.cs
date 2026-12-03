//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using RetroFrame.Avalonia.Controls;

using RetroTerm.Core.Commands;
using RetroTerm.Desktop.Helpers;
using RetroTerm.Desktop.Views;

namespace RetroTerm.Desktop;

/// <summary>
/// The Settings tab (UI style guide section 4): Preferences opens as a tab at the end of the tab
/// strip instead of a window of its own, with Save and Cancel. It is not a terminal tab, so it is
/// kept apart from the session tabs: <see cref="_activeTab"/> stays the terminal that was in front,
/// and everything that reads the active terminal (zoom, status, MCP) keeps working while the
/// Settings tab is showing. Choosing a terminal tab hides it; its header stays until it is closed.
/// </summary>
public partial class MainWindow
{
    private PreferencesView? _settingsView;
    private Border? _settingsHeader;
    private TextBlock? _settingsTitle;
    private TabCloseButton? _settingsCloseButton;

    /// <summary>
    /// The Settings tab's close button, or null while the tab is not open. For tests.
    /// </summary>
    internal TabCloseButton? SettingsCloseButtonForTesting => _settingsCloseButton;

    /// <summary>True while the Settings tab is the one in front.</summary>
    private bool _settingsShown;

    /// <summary>The open Settings tab's content, or null when it is not open. For tests.</summary>
    internal PreferencesView? SettingsViewForTesting => _settingsView;

    /// <summary>True while the Settings tab is the one in front. For tests.</summary>
    internal bool IsSettingsShownForTesting => _settingsShown;

    /// <summary>
    /// Answers the "Save changes?" question in place of the dialog, for tests: given the message,
    /// returns "save", "discard" or "cancel", as <see cref="ErrorDialogHelper.ShowSavePromptAsync"/> does.
    /// </summary>
    internal Func<string, Task<string>>? SavePromptForTesting { get; set; }

    /// <summary>
    /// Opens the Settings tab, or brings it to the front when it is already open (one copy only).
    /// </summary>
    internal void OpenSettingsTab()
    {
        if (_settingsView == null)
        {
            _settingsView = new PreferencesView
            {
                ThemeCommand = name => RunUiCommandAsync("ui.theme.set", "theme", name),
                ModeCommand = mode => RunUiCommandAsync("ui.theme.mode", "mode", mode),
                IconsCommand = coloured => RunUiCommandAsync("ui.icons.coloured", "on", coloured ? "true" : "false"),
                SettingsCommand = name => RunUiCommandAsync(name),
            };
            _settingsView.Finished += _ => RemoveSettingsTab();
            _settingsHeader = CreateSettingsHeader();
            _tabStrip?.Children.Add(_settingsHeader);
            UpdateTabScrollButtons();
        }

        ShowSettingsTab();
    }

    /// <summary>
    /// What ui.settings.open, ui.settings.save and ui.settings.cancel do. The menu item and the
    /// tab's Save and Cancel buttons run those commands, so this is the one place they act.
    /// </summary>
    /// <param name="action">
    /// "open", "save" or "cancel".
    /// </param>
    /// <returns>
    /// What happened. Save and Cancel fail when the tab is not open; a Save that could not write
    /// the file fails with the reason the red strip shows.
    /// </returns>
    internal CommandResult RunSettings(string action)
    {
        if (action == "open")
        {
            OpenSettingsTab();
            return CommandResult.Ok("settings: open");
        }

        if (_settingsView == null)
            return CommandResult.Fail("the Settings tab is not open; ui.settings.open opens it");

        if (action == "save")
        {
            PreferencesView view = _settingsView;
            return view.Save()
                ? CommandResult.Ok("settings: saved and closed")
                : CommandResult.Fail(view.SaveError ?? "the settings could not be saved");
        }

        if (action == "cancel")
        {
            _settingsView.Cancel();
            return CommandResult.Ok("settings: changes thrown away and closed");
        }

        return CommandResult.Fail("unknown settings action " + action);
    }

    /// <summary>
    /// What ui.settings.open section= does: opens the Settings tab (or brings it to the front) at
    /// that section.
    /// </summary>
    /// <param name="section">
    /// The section's title, in any case.
    /// </param>
    /// <returns>
    /// What happened, or the sections there are.
    /// </returns>
    internal CommandResult OpenSettingsSection(string section)
    {
        OpenSettingsTab();
        PreferencesView view = _settingsView!;
        string? title = view.FindSectionTitle(section);
        if (title == null)
            return CommandResult.Fail("no settings section " + section + "; there are " + view.SectionTitles());
        view.SettingsPage.SelectedSection = title;
        return CommandResult.Ok("settings: open at " + title);
    }

    /// <summary>Puts the Settings tab in front without changing which terminal is active.</summary>
    private void ShowSettingsTab()
    {
        if (_settingsView == null) return;
        if (_activeTab != null) ApplyTabHeaderStyle(_activeTab, false);
        if (_tabContent != null)
        {
            _tabContent.Content = null;
            _tabContent.Content = _settingsView;
        }

        _settingsShown = true;
        ApplySettingsHeaderStyle(true);
    }

    /// <summary>
    /// Called by SelectTab when a terminal tab comes to the front: the Settings tab steps back but
    /// stays open with whatever was typed into it.
    /// </summary>
    private void HideSettingsTab()
    {
        if (!_settingsShown) return;
        _settingsShown = false;
        ApplySettingsHeaderStyle(false);
    }

    /// <summary>
    /// Closes the Settings tab as its close button or Ctrl+W would: with unsaved changes it asks
    /// "Save changes?" first (UI style guide section 4).
    /// </summary>
    /// <returns>True when the tab is gone; false when the user chose Cancel or a Save failed.</returns>
    internal async Task<bool> RequestCloseSettingsTabAsync()
    {
        if (_settingsView == null) return true;
        if (!_settingsView.HasUnsavedChanges)
        {
            RemoveSettingsTab();
            return true;
        }

        // Show the tab, so the user sees what the question is about.
        ShowSettingsTab();
        const string message = "The Settings tab has changes that are not saved. Save them?";
        string answer = SavePromptForTesting != null
            ? await SavePromptForTesting(message)
            : await ErrorDialogHelper.ShowSavePromptAsync(this, message);

        switch (answer)
        {
            case "save":
                // A failed Save keeps the tab open with the red strip saying why.
                return _settingsView.Save();
            case "discard":
                _settingsView.Cancel();
                return true;
            default:
                return false;
        }
    }

    /// <summary>Takes the Settings tab out of the strip and shows the active terminal again.</summary>
    private void RemoveSettingsTab()
    {
        if (_settingsView == null) return;
        if (_settingsHeader != null) _tabStrip?.Children.Remove(_settingsHeader);
        bool wasShown = _settingsShown;
        _settingsView = null;
        _settingsHeader = null;
        _settingsTitle = null;
        _settingsCloseButton = null;
        _settingsShown = false;
        UpdateTabScrollButtons();

        if (wasShown && _activeTab != null)
        {
            if (_tabContent != null)
            {
                _tabContent.Content = null;
                _tabContent.Content = _activeTab.Control;
            }

            ApplyTabHeaderStyle(_activeTab, true);
            _activeTab.Control.Focus();
        }
    }

    /// <summary>The Settings tab's header: a gear, the word Settings and a close button, drawn
    /// like a terminal tab's header so the strip reads as one row.</summary>
    private Border CreateSettingsHeader()
    {
        var gear = new TextBlock
        {
            Text = "⚙",
            FontSize = 12,
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        gear.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("AccentBrush"));

        _settingsTitle = new TextBlock
        {
            Text = "Settings",
            FontSize = 12,
            Foreground = TabInactiveText,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // RetroFrame's close button, the same as on every terminal tab (UI style guide section 1).
        _settingsCloseButton = new TabCloseButton
        {
            Title = "Settings",
            Margin = new Thickness(6, 4, 8, 4),
        };
        _settingsCloseButton.Click += async (_, _) => await RequestCloseSettingsTabAsync();

        // The panel that directly holds the close button is RetroFrame's tab-host (see the
        // terminal tabs' header in MainWindow.axaml.cs); its padding is inside it for the hover.
        var inner = new DockPanel { LastChildFill = true, Background = s_transparent, Classes = { "tab-host" } };
        DockPanel.SetDock(_settingsCloseButton, global::Avalonia.Controls.Dock.Right);
        inner.Children.Add(_settingsCloseButton);
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        left.Children.Add(gear);
        left.Children.Add(_settingsTitle);
        inner.Children.Add(left);

        var header = new Border
        {
            Child = inner,
            Background = TabInactiveBackground,
            BorderThickness = new Thickness(0, 2, 0, 0),
            BorderBrush = s_transparent,
            Margin = new Thickness(0, 0, 1, 0),
            Cursor = new Cursor(StandardCursorType.Hand),
            Tag = "settings",
        };
        header.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(header).Properties.IsLeftButtonPressed) ShowSettingsTab();
        };
        return header;
    }

    private void ApplySettingsHeaderStyle(bool active)
    {
        if (_settingsHeader == null) return;
        _settingsHeader.Background = active ? TabActiveBackground : TabInactiveBackground;
        _settingsHeader.BorderBrush = active ? TabAccent : s_transparent;
        if (_settingsTitle != null)
        {
            _settingsTitle.Foreground = active ? TabActiveText : TabInactiveText;
            _settingsTitle.FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal;
        }

        // RetroFrame shows the close button while the tab is in front, and on hover otherwise,
        // as on every other tab (UI style guide section 1).
        (_settingsHeader.Child as Control)?.Classes.Set("chosen", active);
    }
}
