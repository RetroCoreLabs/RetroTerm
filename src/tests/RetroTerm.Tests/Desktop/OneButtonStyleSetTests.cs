//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;

using Xunit;

namespace RetroTerm.Tests.Desktop;

/// <summary>
/// UI style guide section 15 (RetroTerm): there were two button style sets, Primary/Secondary
/// with Danger in DarkTheme.axaml and dialog-primary/secondary/danger in FluentTheme.axaml, plus
/// the green AddAction and the unused fluent-button. Since 2 December 2026 there is one set:
/// Primary, Secondary and Danger. No style and no window may bring one of the others back.
/// </summary>
public class OneButtonStyleSetTests
{
    private static readonly string[] Retired =
    {
        "dialog-primary", "dialog-secondary", "dialog-danger", "AddAction", "fluent-button",
    };

    [Fact]
    public void NoWindowOrStyleUsesARetiredButtonClass()
    {
        string desktop = Path.Combine(RepoRoot(), "src", "RetroTerm.Desktop");
        int scanned = 0;
        string[] patterns = { "*.cs", "*.axaml" };
        for (int p = 0; p < patterns.Length; p++)
        {
            string[] files = Directory.GetFiles(desktop, patterns[p], SearchOption.AllDirectories);
            for (int f = 0; f < files.Length; f++)
            {
                string path = files[f];
                if (path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                    || path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                {
                    continue;
                }

                scanned++;
                string text = File.ReadAllText(path);
                for (int r = 0; r < Retired.Length; r++)
                {
                    // As a class it appears quoted ("dialog-primary"), after a dot in a selector
                    // (Button.dialog-primary) or first in a class list (Classes="dialog-primary pf-action").
                    string name = Retired[r];
                    bool used = text.Contains("\"" + name + "\"", StringComparison.Ordinal)
                        || text.Contains("." + name, StringComparison.Ordinal)
                        || text.Contains("\"" + name + " ", StringComparison.Ordinal)
                        || text.Contains(" " + name + "\"", StringComparison.Ordinal);
                    Assert.False(used, Path.GetFileName(path) + " uses the retired button class " + name + "; use Primary, Secondary or Danger");
                }
            }
        }

        Assert.True(scanned > 50, "scanned only " + scanned + " files");
    }

    [Fact]
    public void TheOneSetIsDefinedWithTheGuidesMinimumWidth()
    {
        string theme = File.ReadAllText(Path.Combine(RepoRoot(), "src", "RetroTerm.Desktop", "Styles", "DarkTheme.axaml"));
        string[] set = { "Primary", "Secondary", "Danger" };
        for (int i = 0; i < set.Length; i++)
        {
            string head = "<Style Selector=\"Button." + set[i] + "\">";
            int at = theme.IndexOf(head, StringComparison.Ordinal);
            Assert.True(at >= 0, "DarkTheme.axaml has no style for Button." + set[i]);
            int end = theme.IndexOf("</Style>", at, StringComparison.Ordinal);
            string block = theme.Substring(at, end - at);
            Assert.True(block.Contains("<Setter Property=\"MinWidth\" Value=\"80\"/>", StringComparison.Ordinal),
                "Button." + set[i] + " has no minimum width of 80 (UI style guide section 6)");
        }
    }

    private static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "src", "RetroTerm.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        Assert.NotNull(dir);
        return dir;
    }
}
