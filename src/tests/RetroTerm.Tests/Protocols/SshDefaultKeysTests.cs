//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;

using RetroTerm.Core.Protocols.Net;

using Xunit;

namespace RetroTerm.Tests.Protocols;

/// <summary>
/// SSH with no password offers the user's own key files, in OpenSSH's order (10 December 2026:
/// passwords are never saved, so Ronny's ubuntu18 login was lost at every restart; he asked that his
/// keys be used). Each test works in its own temporary folder and removes it.
/// </summary>
public sealed class SshDefaultKeysTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "rt-sshkeys-" + Guid.NewGuid().ToString("N"));

    public SshDefaultKeysTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void OnlyKeyFilesThatExistAreFoundInOpenSshOrder()
    {
        File.WriteAllText(Path.Combine(_folder, "id_ed25519"), "x");
        File.WriteAllText(Path.Combine(_folder, "id_rsa"), "x");
        File.WriteAllText(Path.Combine(_folder, "id_rsa.pub"), "x");

        var found = SshDefaultKeys.Find(_folder);

        Assert.Equal(2, found.Count);
        Assert.EndsWith("id_rsa", found[0]);
        Assert.EndsWith("id_ed25519", found[1]);
    }

    [Fact]
    public void AnEmptyFolderHasNoKeys()
    {
        Assert.Empty(SshDefaultKeys.Find(_folder));
    }

    [Fact]
    public void AFileThatIsNotAKeyIsLeftOutSoThePasswordPromptCanStillShow()
    {
        File.WriteAllText(Path.Combine(_folder, "id_rsa"), "this is not a key");
        var connection = new SSHConnection("example.invalid", 22, "user", null) { DefaultKeyFolder = _folder };

        Assert.False(connection.HasDefaultKeys);
    }
}
