//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;

namespace RetroTerm.Core.Protocols.Net;

/// <summary>
/// The user's own SSH key files, offered when a connection has no password, as OpenSSH's ssh does.
/// </summary>
/// <remarks>
/// <para>
/// Why: Ronny's saved password for ubuntu18 was forgotten at every restart, because passwords are
/// deliberately never written to the settings file (HostConfiguration.Password is JsonIgnore'd).
/// He has keys in his own .ssh folder and asked that they be used (10 December 2026).
/// </para>
/// <para>
/// The order is the order OpenSSH offered them in a verbose login to ubuntu18 the same day
/// (id_rsa first), and the file names are OpenSSH's default identity files. Only files that exist
/// are returned; a key that needs a passphrase cannot be loaded without one and is skipped by the
/// caller, which then falls back to the password prompt.
/// </para>
/// </remarks>
public static class SshDefaultKeys
{
    /// <summary>
    /// OpenSSH's default identity file names, in the order they are offered.
    /// </summary>
    public static readonly string[] FileNames = { "id_rsa", "id_ecdsa", "id_ed25519" };

    /// <summary>
    /// The .ssh folder in the user's home folder.
    /// </summary>
    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh");

    /// <summary>
    /// The default key files that exist in a folder, in offering order.
    /// </summary>
    /// <param name="folder">
    /// The folder to look in; the user's .ssh folder when null.
    /// </param>
    /// <returns>
    /// Full paths, possibly none.
    /// </returns>
    public static List<string> Find(string? folder = null)
    {
        string root = folder ?? DefaultFolder;
        var found = new List<string>(FileNames.Length);
        for (int i = 0; i < FileNames.Length; i++)
        {
            string path = Path.Combine(root, FileNames[i]);
            if (File.Exists(path)) found.Add(path);
        }

        return found;
    }
}
