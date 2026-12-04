//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using RetroFrame.Storage;
using RetroTerm.Core.Storage;
using RetroTerm.Desktop.Storage;
using Xunit;

namespace RetroTerm.Tests.Desktop;

/// <summary>
/// Where RetroTerm keeps its files (AppStorage, DataFolders, UI style guide section 17), with
/// temporary folders standing in for the user's folder, the local application data folder and the
/// old %APPDATA% place. The real folders are never touched.
/// </summary>
// In the Avalonia collection because DataFolders is one shared setting: the UI tests read it
// (the Storage page, preferences.txt), so the two must never run at the same time.
[Collection("Avalonia")]
public sealed class AppStorageTests : IDisposable
{
    private readonly string _root;
    private readonly string _home;
    private readonly string _local;
    private readonly string _oldRoot;
    private readonly string _old;

    public AppStorageTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "retroterm-appstorage-" + Guid.NewGuid().ToString("N"));
        _home = Path.Combine(_root, "User");
        _local = Path.Combine(_root, "Local");
        _oldRoot = Path.Combine(_root, "Roaming");
        _old = Path.Combine(_oldRoot, "RetroTerm");
        Directory.CreateDirectory(_old);
    }

    public void Dispose()
    {
        AppStorage.ResetForTesting();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void SettingsGoToTheDataRootAndLogsToTheLocalFolder()
    {
        var folders = new AppFolders("RetroTerm", _home, _local, _oldRoot);
        AppStorage.Start(folders);

        // No data-root.json: the fixed folder, the user's folder then RetroTerm, IS the data root,
        // and the settings folder is inside it.
        string dataRoot = Path.Combine(_home, "RetroTerm");
        Assert.Equal(dataRoot, folders.Home);
        Assert.Equal(folders.Settings, DataFolders.Settings);
        Assert.StartsWith(dataRoot + Path.DirectorySeparatorChar, DataFolders.Settings);
        Assert.Equal(Path.Combine(folders.Settings, "preferences.txt"), DataFolders.InSettings("preferences.txt"));
        Assert.True(Directory.Exists(DataFolders.Settings));
        Assert.True(Directory.Exists(folders.Themes));
        Assert.True(Directory.Exists(folders.Exports));

        // Logs in the local application data folder, never in the data root.
        Assert.Equal(folders.Logs, DataFolders.Logs);
        Assert.StartsWith(Path.Combine(_local, "RetroTerm") + Path.DirectorySeparatorChar, DataFolders.Logs);
        Assert.True(Directory.Exists(DataFolders.Logs));
        Assert.Empty(AppStorage.NotMoved);
    }

    [Fact]
    public void BeginSetsOnlyTheLogsFolderUntilStartRuns()
    {
        var folders = new AppFolders("RetroTerm", _home, _local, _oldRoot);
        AppStorage.Begin(folders);

        // Before the data root is checked (the missing-home question), settings stay at the old place.
        Assert.Equal(folders.Logs, DataFolders.Logs);
        Assert.Equal(DataFolders.OldRoot, DataFolders.Settings);

        AppStorage.Start();
        Assert.Equal(folders.Settings, DataFolders.Settings);
    }

    [Fact]
    public void OldFilesAreCopiedOnceAndTheOldOnesStay()
    {
        File.WriteAllText(Path.Combine(_old, "host-configurations.json"), "old");
        Directory.CreateDirectory(Path.Combine(_old, "scripts"));
        File.WriteAllText(Path.Combine(_old, "scripts", "a.rts"), "x");
        File.WriteAllText(Path.Combine(_old, "crash.log"), "crash");

        AppStorage.Start(new AppFolders("RetroTerm", _home, _local, _oldRoot));

        Assert.Equal("old", File.ReadAllText(DataFolders.InSettings("host-configurations.json")));
        Assert.True(File.Exists(Path.Combine(DataFolders.InSettings("scripts"), "a.rts")));
        Assert.Equal("crash", File.ReadAllText(DataFolders.InLogs("crash.log")));
        Assert.True(File.Exists(Path.Combine(_old, "host-configurations.json")), "the old file is never deleted");

        // A second start does not copy over what is already at the new place.
        File.WriteAllText(DataFolders.InSettings("host-configurations.json"), "new");
        AppStorage.Start(new AppFolders("RetroTerm", _home, _local, _oldRoot));
        Assert.Equal("new", File.ReadAllText(DataFolders.InSettings("host-configurations.json")));
    }

    [Fact]
    public void WhatDoesNotFitStaysAtTheOldPlaceAndIsReported()
    {
        File.WriteAllText(Path.Combine(_old, "known_hosts.json"), new string('k', 5000));

        AppStorage.Start(new AppFolders("RetroTerm", _home, _local, _oldRoot, _ => 100));

        Assert.Equal(Path.Combine(_old, "known_hosts.json"), DataFolders.InSettings("known_hosts.json"));
        Assert.Single(AppStorage.NotMoved);
        Assert.Contains("known_hosts.json", AppStorage.NotMoved[0]);
        Assert.Contains("free", AppStorage.NotMoved[0]);
    }
}
