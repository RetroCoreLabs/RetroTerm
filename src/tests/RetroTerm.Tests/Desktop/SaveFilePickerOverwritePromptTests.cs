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
/// Every save picker in RetroTerm asks before it overwrites a file: each FilePickerSaveOptions
/// sets ShowOverwritePrompt = true.
/// </summary>
/// <remarks>
/// <para>
/// Why it must be set, read from Avalonia 12.1.3's source on 30 November 2026
/// (docs\PLAN.md research note): when ShowOverwritePrompt is left null, Windows asks (Avalonia
/// only clears FOS_OVERWRITEPROMPT when it is false) and Avalonia's own managed picker asks
/// (null counts as true), but the GTK picker on Linux does NOT ask (GtkNativeFileDialogs passes
/// ShowOverwritePrompt ?? false to gtk_file_chooser_set_do_overwrite_confirmation). GTK is what
/// Linux falls back to when the desktop portal picker is not there.
/// </para>
/// <para>
/// A source check rather than a UI test: a native file picker cannot be opened headless, and the
/// option is only read by the platform picker.
/// </para>
/// </remarks>
public class SaveFilePickerOverwritePromptTests
{
    [Fact]
    public void EverySavePickerAsksBeforeOverwriting()
    {
        string desktop = Path.Combine(RepoRoot(), "src", "RetroTerm.Desktop");
        string[] files = Directory.GetFiles(desktop, "*.cs", SearchOption.AllDirectories);
        int found = 0;
        for (int f = 0; f < files.Length; f++)
        {
            string path = files[f];
            if (path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                continue;
            }

            string text = File.ReadAllText(path);
            int at = 0;
            while ((at = text.IndexOf("FilePickerSaveOptions", at, StringComparison.Ordinal)) >= 0)
            {
                // Only "new ...FilePickerSaveOptions": the object initialiser that follows, up to
                // its closing brace at the same depth, must set the prompt.
                int open = text.IndexOf('{', at);
                bool isNew = text.LastIndexOf("new ", at, StringComparison.Ordinal) >= at - 40;
                at += "FilePickerSaveOptions".Length;
                if (!isNew || open < 0)
                {
                    continue;
                }

                int depth = 0;
                int close = open;
                for (; close < text.Length; close++)
                {
                    if (text[close] == '{') depth++;
                    else if (text[close] == '}' && --depth == 0) break;
                }

                string initialiser = text.Substring(open, close - open);
                found++;
                Assert.True(initialiser.Contains("ShowOverwritePrompt = true", StringComparison.Ordinal),
                    Path.GetFileName(path) + ": a save picker without ShowOverwritePrompt = true (GTK on Linux would overwrite without asking)");
            }
        }

        // Five on 30 November 2026; a scan that finds none has stopped looking.
        Assert.True(found >= 5, "found only " + found + " save pickers");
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
