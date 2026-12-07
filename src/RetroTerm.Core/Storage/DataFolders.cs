//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;

namespace RetroTerm.Core.Storage;

/// <summary>
/// The two folders RetroTerm keeps its files in: Settings (preferences, connections, scripts, key
/// bindings, colour schemes, fonts, SSH known hosts), inside the data root, and Logs (logs and
/// crash.log), in the local application data folder (UI style guide section 17).
/// </summary>
/// <remarks>
/// <para><b>One place</b></para>
/// Every reader and writer of a RetroTerm file asks this class for its folder. Where the folders
/// ARE is decided once, at start, by the desktop app through RetroFrame's AppFolders
/// (RetroTerm.Desktop, AppStorage), which calls <see cref="Use"/>. Ronny, 4 December 2026: where the
/// data lives may still change, so nothing else may build these paths.
///
/// <para><b>Before Use is called</b></para>
/// The old place: %APPDATA%\RetroTerm for settings and %APPDATA%\RetroTerm\logs for logs. That is
/// what every file used before the move, so a program that never calls Use (the test server, a
/// test) behaves exactly as before.
/// </remarks>
public static class DataFolders
{
    private static string? _settings;
    private static string? _logs;

    // A file or folder that stayed at the old place because it did not fit at the new one
    // (AppFolders.CopyOld said NotEnoughSpace): its name and the path to use instead.
    private static readonly Dictionary<string, string> s_stayed = new(StringComparer.OrdinalIgnoreCase);

    // Set once by the test run (RetroTerm.Tests, TestRunSettingsFolder) so that no test reads or
    // writes the user's real %APPDATA%\RetroTerm. Null in the app.
    private static string? s_oldRootForTesting;

    /// <summary>
    /// The old settings folder, %APPDATA%\RetroTerm: where every file was kept before December 2026.
    /// </summary>
    public static string OldRoot => s_oldRootForTesting ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RetroTerm");

    /// <summary>
    /// Puts the old settings folder somewhere else for the whole test run.
    /// </summary>
    /// <remarks>
    /// Until 7 December 2026 nothing in the test run moved it, so tests read the user's own saved key
    /// bindings and wrote his push-keys.json through ProgrammableKeysDialog (BUGS.md B63). Setting
    /// the old place rather than the settings folder is what makes it hold: <see cref="Reset"/>, and
    /// AppStorage when it starts, both go back to the old place.
    /// </remarks>
    /// <param name="folder">
    /// The folder to use instead of %APPDATA%\RetroTerm.
    /// </param>
    internal static void UseOldRootForTesting(string folder)
    {
        s_oldRootForTesting = folder ?? throw new ArgumentNullException(nameof(folder));
    }

    /// <summary>
    /// The folder settings files are kept in.
    /// </summary>
    public static string Settings => _settings ?? OldRoot;

    /// <summary>
    /// The folder log files and crash.log are kept in.
    /// </summary>
    public static string Logs => _logs ?? Path.Combine(OldRoot, "logs");

    /// <summary>
    /// Sets both folders. Called once at start by the desktop app, and by tests with temporary
    /// folders.
    /// </summary>
    /// <param name="settings">
    /// The settings folder.
    /// </param>
    /// <param name="logs">
    /// The logs folder.
    /// </param>
    public static void Use(string settings, string logs)
    {
        UseSettings(settings);
        UseLogs(logs);
    }

    /// <summary>
    /// Sets the settings folder alone. The desktop app calls it once the data root is known to be
    /// there (after the missing-home question), and again when the data root moves.
    /// </summary>
    /// <param name="settings">
    /// The settings folder.
    /// </param>
    public static void UseSettings(string settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    /// <summary>
    /// Sets the logs folder alone. The desktop app calls it first thing at start: the logs folder
    /// never moves and does not hang on the data root, so a crash during start-up already lands there.
    /// </summary>
    /// <param name="logs">
    /// The logs folder.
    /// </param>
    public static void UseLogs(string logs)
    {
        _logs = logs ?? throw new ArgumentNullException(nameof(logs));
    }

    /// <summary>
    /// Goes back to the old place. For tests.
    /// </summary>
    public static void Reset()
    {
        _settings = null;
        _logs = null;
        s_stayed.Clear();
    }

    /// <summary>
    /// Records where one file or folder is used from when that is not its folder: the copy result's
    /// UsePath, when the copy to the new place did not fit.
    /// </summary>
    /// <param name="name">
    /// The file or folder name, as passed to <see cref="InSettings"/> or <see cref="InLogs"/>.
    /// </param>
    /// <param name="path">
    /// The full path to use for it.
    /// </param>
    public static void UsePathFor(string name, string path)
    {
        s_stayed[name] = path ?? throw new ArgumentNullException(nameof(path));
    }

    /// <summary>
    /// A file or folder inside the settings folder.
    /// </summary>
    /// <param name="name">
    /// Its name.
    /// </param>
    /// <returns>
    /// The full path.
    /// </returns>
    public static string InSettings(string name) =>
        s_stayed.TryGetValue(name, out string? path) ? path : Path.Combine(Settings, name);

    /// <summary>
    /// A file inside the logs folder.
    /// </summary>
    /// <param name="name">
    /// Its name.
    /// </param>
    /// <returns>
    /// The full path.
    /// </returns>
    public static string InLogs(string name) =>
        s_stayed.TryGetValue(name, out string? path) ? path : Path.Combine(Logs, name);
}
