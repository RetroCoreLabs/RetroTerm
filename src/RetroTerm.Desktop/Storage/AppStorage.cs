//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using RetroFrame.Storage;
using RetroTerm.Core.Storage;

namespace RetroTerm.Desktop.Storage;

/// <summary>
/// Decides, once at start, where RetroTerm keeps its files, through RetroFrame's AppFolders, and
/// copies the files from the old place the first time.
/// </summary>
/// <remarks>
/// <para><b>Where things go (UI style guide section 17, 4 December 2026)</b></para>
/// The fixed folder is the user's folder, then RetroTerm (no space, no folder in between). It may
/// hold data-root.json, a pointer to the data root; with no pointer the fixed folder IS the data
/// root (<see cref="AppFolders.Home"/>). Settings, connections, scripts, key bindings, colour
/// schemes, fonts and SSH known hosts go to <see cref="AppFolders.Settings"/>, inside the data root;
/// user themes to <see cref="AppFolders.Themes"/> and exports to <see cref="AppFolders.Exports"/>,
/// also inside it. Logs and crash.log go to <see cref="AppFolders.Logs"/>, in the local application
/// data folder, which never moves. The old place is %APPDATA%\RetroTerm (<see cref="AppFolders.Old"/>).
///
/// <para><b>Two steps</b></para>
/// <see cref="Begin"/> runs first in Program.Main: it only sets the logs folder, which does not hang
/// on the data root, so a crash during start-up is already written there. <see cref="Start()"/> runs
/// in App after HomeFolderCheck has made sure the data root is there (a pointer can name a drive
/// that is unplugged), and before the theme and the main window read anything.
///
/// <para><b>One place</b></para>
/// This class and <see cref="DataFolders"/> are the only code that knows where RetroTerm's files
/// live. Everything else asks DataFolders.
///
/// <para><b>Copy, never move; and always the copy result's UsePath</b></para>
/// AppFolders.CopyOld copies a file or folder once, only when the new place has none, never deletes
/// the old one, and refuses when it does not fit. Its UsePath is what RetroTerm uses from then on:
/// the new path, or the OLD path when the copy did not fit (NotEnoughSpace) or failed part-way.
/// Those cases are kept in <see cref="NotMoved"/> and shown on the Storage page in Settings, with
/// how much room was needed and how much was free.
/// </remarks>
public static class AppStorage
{
    /// <summary>
    /// Every file and folder RetroTerm keeps in the settings folder, by its name in the old place.
    /// </summary>
    internal static readonly string[] SettingsItems =
    [
        "preferences.txt",            // ThemeManager: theme, window places, the Preferences fields
        "host-configurations.json",   // ConfigurationManager: the saved connections
        "gateway-settings.json",      // GatewaySettings
        "gateway-disk-settings.json", // GatewayDiskSettings
        "scripts",                    // ScriptLibrary
        "tdv-key-bindings.json",      // TDVKeyBindingConfiguration
        "alt-key-config.json",        // TDVKeyBindingConfiguration, the older file it reads once
        "push-keys.json",             // TDVPushKeyConfiguration
        "3270-key-maps",              // Ibm3270KeyMapStore
        "colour-schemes",             // ColourSchemeStore
        "terminal-colours.json",      // UserTerminalColourStore, read once into the colour schemes
        "fonts",                      // InstalledFonts
        "known_hosts.json",           // SSHHostKeyManager
    ];

    /// <summary>
    /// The log files kept in the logs folder that are copied from the old place.
    /// </summary>
    /// <remarks>
    /// Only crash.log: it is one file that grows across runs and is worth keeping. The old dated
    /// session logs stay where they are.
    /// </remarks>
    internal static readonly string[] LogItems = ["crash.log"];

    private static readonly List<string> s_notMoved = new();

    /// <summary>
    /// The folders in use, once <see cref="Begin"/> has run.
    /// </summary>
    public static AppFolders? Folders { get; private set; }

    /// <summary>
    /// One plain line for each file or folder that is still used from the old place, saying why:
    /// for NotEnoughSpace, how much room it needs and how much is free.
    /// </summary>
    public static IReadOnlyList<string> NotMoved => s_notMoved;

    /// <summary>
    /// The first step, in Program.Main before Avalonia starts: remembers the folders, makes the logs
    /// folder, copies crash.log from the old place once, and points <see cref="DataFolders.Logs"/> at it.
    /// </summary>
    /// <param name="folders">
    /// The folders: <c>AppFolders.For("RetroTerm")</c> at start, temporary ones in a test.
    /// </param>
    public static void Begin(AppFolders folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        if (Folders != null)
        {
            Folders.HomeChanged -= OnHomeChanged;
        }

        Folders = folders;
        s_notMoved.Clear();
        DataFolders.Reset();
        Directory.CreateDirectory(folders.Logs);
        for (int i = 0; i < LogItems.Length; i++)
        {
            Copy(folders, LogItems[i], folders.Logs);
        }

        DataFolders.UseLogs(folders.Logs);
    }

    /// <summary>
    /// The second step, once the data root is known to be there (after
    /// HomeFolderCheck.ResolveMissingHomeAsync): makes the folders, copies what is missing from the
    /// old place, and points <see cref="DataFolders.Settings"/> at the settings folder.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="Begin"/> has not run.
    /// </exception>
    public static void Start()
    {
        AppFolders folders = Folders ?? throw new InvalidOperationException("AppStorage.Begin has not run.");
        if (!folders.Create())
        {
            // The data root is missing although the question said it was there (unplugged in
            // between). Nothing is made on a missing drive; the old place stays in use and says so.
            s_notMoved.Add("The data folder " + folders.Home + " is not there, so the settings are still used from "
                + DataFolders.Settings + ".");
            return;
        }

        // Create makes the root, Themes and Exports only; the settings folder is ours to make.
        Directory.CreateDirectory(folders.Settings);
        for (int i = 0; i < SettingsItems.Length; i++)
        {
            Copy(folders, SettingsItems[i], folders.Settings);
        }

        DataFolders.UseSettings(folders.Settings);
        folders.HomeChanged -= OnHomeChanged;
        folders.HomeChanged += OnHomeChanged;
    }

    /// <summary>
    /// Both steps at once, for tests and for a start that needs no question.
    /// </summary>
    /// <param name="folders">
    /// The folders.
    /// </param>
    public static void Start(AppFolders folders)
    {
        Begin(folders);
        Start();
    }

    /// <summary>
    /// Forgets the folders and the not-moved list, and puts DataFolders back at the old place.
    /// For tests.
    /// </summary>
    internal static void ResetForTesting()
    {
        if (Folders != null)
        {
            Folders.HomeChanged -= OnHomeChanged;
        }

        Folders = null;
        s_notMoved.Clear();
        DataFolders.Reset();
    }

    // The data root moved (the Storage page), was picked by hand or found again: files written from
    // now on through DataFolders go to the new settings folder. A store that already holds its path
    // (the saved connections, the colour schemes) keeps writing where it read from until the next
    // start; MoveHome copies the whole data root first, so nothing is lost either way.
    private static void OnHomeChanged(string home)
    {
        AppFolders? folders = Folders;
        if (folders != null)
        {
            Directory.CreateDirectory(folders.Settings);
            DataFolders.UseSettings(folders.Settings);
        }
    }

    private static void Copy(AppFolders folders, string name, string toFolder)
    {
        string usePath;
        try
        {
            CopyResult r = folders.CopyOld(name, toFolder);
            usePath = r.UsePath;
            if (r.Outcome == CopyOutcome.NotEnoughSpace)
            {
                s_notMoved.Add(name + " is still used from " + r.UsePath + ": it needs " + Size(r.Needed)
                    + " and " + Size(r.Free) + " is free at " + toFolder + ".");
            }
        }
        catch (IOException ex)
        {
            // CopyOld took the half copy away again; the old place is the only complete one, so it
            // stays in use, and the reason is shown.
            usePath = folders.Old != null ? Path.Combine(folders.Old, name) : Path.Combine(toFolder, name);
            s_notMoved.Add(name + " is still used from " + usePath + ": copying it failed (" + ex.Message + ").");
        }

        if (!string.Equals(usePath, Path.Combine(toFolder, name), StringComparison.OrdinalIgnoreCase))
        {
            DataFolders.UsePathFor(name, usePath);
        }
    }

    private static string Size(long bytes)
    {
        const double Kb = 1024.0;
        const double Mb = Kb * 1024.0;
        const double Gb = Mb * 1024.0;
        var c = System.Globalization.CultureInfo.InvariantCulture;
        return bytes switch
        {
            < 1024 => bytes.ToString(c) + " bytes",
            < 1024 * 1024 => (bytes / Kb).ToString("0.0", c) + " KB",
            < 1024L * 1024 * 1024 => (bytes / Mb).ToString("0.0", c) + " MB",
            _ => (bytes / Gb).ToString("0.0", c) + " GB",
        };
    }
}
