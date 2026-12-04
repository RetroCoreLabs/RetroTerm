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

    /// <summary>
    /// The Settings tab's close button in the strip, or null while the tab is not open. For tests.
    /// </summary>
    internal TabCloseButton? SettingsCloseButtonForTesting => FindPageTabsPart<TabCloseButton>("TabClose_" + SettingsTabKey);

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
                TabStyleCommand = style => RunUiCommandAsync("ui.tabs.style", "style", style),
                SettingsCommand = name => RunUiCommandAsync(name),
            };
            _settingsView.Finished += _ => RemoveSettingsTab();

            // At the end of the strip, with RetroFrame's close button like every terminal tab
            // (UI style guide section 1); closing it asks about unsaved changes (MayClose in
            // MainWindow.PageTabs.cs runs RequestCloseSettingsTabAsync).
            ShowInStrip(() => _pageTabs?.Open(SettingsTabKey, "Settings", _emptyTabPage));

            // The gear, and "Unsaved changes" as the second line while there are some
            // (MainWindow.PageTabs.cs, UpdateSettingsTabLook).
            _settingsView.UnsavedChangesChanged += UpdateSettingsTabLook;
            UpdateSettingsTabLook();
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
        ShowPageTab(SettingsTabKey);
    }

    /// <summary>
    /// Called by SelectTab when a terminal tab comes to the front: the Settings tab steps back but
    /// stays open with whatever was typed into it.
    /// </summary>
    private void HideSettingsTab()
    {
        if (!_settingsShown) return;

        // The strip moves its card to the terminal tab SelectTab shows next.
        _settingsShown = false;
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
        RemovePageTab(SettingsTabKey);
        bool wasShown = _settingsShown;
        _settingsView = null;
        _settingsShown = false;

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
}
