//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using RetroTerm.Core.Storage;

namespace RetroTerm.Tests;

/// <summary>
/// Gives the whole test run a settings folder of its own, so no test reads or writes the user's
/// real %APPDATA%\RetroTerm.
/// </summary>
/// <remarks>
/// Until 7 December 2026 nothing did this. The shared key settings loaded the user's own saved key
/// bindings when a test did not reset them, and ProgrammableKeysDialog saved the test run's push
/// keys into the user's real push-keys.json every time a window test closed it (BUGS.md B63). The
/// folder is %TEMP%\RetroTerm.Tests\ followed by the process id; it is deleted when the run ends,
/// and folders left by earlier runs whose process is gone are deleted when the next run starts.
/// </remarks>
internal static class TestRunSettingsFolder
{
    /// <summary>
    /// The folder this run uses in place of %APPDATA%\RetroTerm.
    /// </summary>
    internal static string Folder { get; private set; } = "";

    /// <summary>
    /// Runs once, when the test assembly is loaded and before any test.
    /// </summary>
    [ModuleInitializer]
    internal static void Initialize()
    {
        string parent = Path.Combine(Path.GetTempPath(), "RetroTerm.Tests");
        RemoveFoldersOfEndedRuns(parent);

        Folder = Path.Combine(parent, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(Folder);
        DataFolders.UseOldRootForTesting(Folder);
        DataFolders.Reset();

        AppDomain.CurrentDomain.ProcessExit += (_, _) => TryDelete(Folder);
    }

    private static void RemoveFoldersOfEndedRuns(string parent)
    {
        if (!Directory.Exists(parent)) return;
        string[] folders = Directory.GetDirectories(parent);
        for (int i = 0; i < folders.Length; i++)
        {
            // Only a folder named by a process id that is no longer running: another session's test
            // run on this machine may be using its own folder right now.
            if (!int.TryParse(Path.GetFileName(folders[i]), out int pid) || IsRunning(pid)) continue;
            TryDelete(folders[i]);
        }
    }

    private static bool IsRunning(int pid)
    {
        try
        {
            using Process process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // A file still open (a log being written as the process ends). The next run removes it.
        }
        catch (UnauthorizedAccessException)
        {
            // As above.
        }
    }
}
