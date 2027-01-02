//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using RetroTerm.Core.Configuration;
using SkiaSharp;
using Xunit;

namespace RetroTerm.Tests.ManualTests;

/// <summary>
/// The check run BEFORE Claude asks Ronny to test anything by hand (docs\manual-tests). It fails
/// when a picture a case names is missing, empty or not a picture, when an open session of the run sheet does not
/// name its terminal, machine and build, or when the published RetroTerm.Desktop.exe was built from older
/// code than the checkout.
/// </summary>
/// <remarks>
/// <para>
/// Recommended on 26 August 2026 and chosen by Ronny on 26 December 2026 (PLAN.md Q3c). Every rule
/// here is a way a hand-test sitting has already been wasted: on 29 August 2026 Ronny was asked to
/// judge a live case in a binary a day old, saw a blank screen, and two wrong diagnoses followed
/// before anybody noticed the build (CLAUDE.md, "A green build does not mean the app can be shipped").
/// </para>
/// <para>
/// Category Preflight, so it is in neither routine gate nor the GitHub run: it depends on this
/// machine's state - a fresh publish (src\tools\build-release.bat) and pictures rendered by a test run
/// shortly before. Run it with: dotnet test src\RetroTerm.slnx --filter "Category=Preflight". It is
/// RED whenever the published exe is older than the code, and that is its purpose.
/// </para>
/// </remarks>
[Trait("Category", "Preflight")]
public class HandTestPreflightTests
{
    // `name.png` or `name.gif` in backticks, the way the case documents name pictures. A name with a
    // star stands for a family of pictures, and at least one of the family must be there.
    private static readonly Regex PictureName = new Regex("`([A-Za-z0-9_*.\\-]+\\.(?:png|gif))`", RegexOptions.Compiled);

    [Fact]
    public void EveryPictureTheCasesNameIsThereAndHasSomethingOnIt()
    {
        string root = RepoRoot();
        string[] folders =
        {
            // Rendered by the headless UI tests on every run (gitignored).
            Path.Combine(root, "src", "tests", "RetroTerm.Tests", "Avalonia", "images", "rendered"),
            // hackerb9's vt340test photographs of real hardware, fetched on demand.
            Path.Combine(root, "src", "tests", "RetroTerm.Tests", "Conformance", "vt340test"),
        };

        string[] cases = Directory.GetFiles(Path.Combine(root, "docs", "manual-tests"), "*.md");
        var problems = new System.Text.StringBuilder();
        for (int c = 0; c < cases.Length; c++)
        {
            MatchCollection names = PictureName.Matches(File.ReadAllText(cases[c]));
            for (int n = 0; n < names.Count; n++)
            {
                string name = names[n].Groups[1].Value;
                string? problem = CheckPicture(folders, name);
                if (problem != null)
                {
                    problems.Append(Path.GetFileName(cases[c])).Append(": ").Append(name).Append(' ').Append(problem).Append('\n');
                }
            }
        }

        Assert.True(problems.Length == 0,
            "pictures the hand-test cases name that cannot be shown (run the fast gate to render them):\n" + problems);
    }

    [Fact]
    public void EveryOpenSessionOfTheRunSheetNamesItsTerminalMachineAndBuild()
    {
        string sheet = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "manual-tests", "RUN-SHEET.md"));
        string[] sections = Regex.Split(sheet, "(?m)^(?=## )");
        string build = PublishedBuild(RepoRoot());
        var problems = new System.Text.StringBuilder();
        int open = 0;
        for (int s = 0; s < sections.Length; s++)
        {
            string section = sections[s];
            if (!section.StartsWith("## Session ", StringComparison.Ordinal))
            {
                continue;
            }

            string heading = section.Substring(0, section.IndexOf('\n') < 0 ? section.Length : section.IndexOf('\n')).Trim();
            if (heading.Contains("CLOSED", StringComparison.Ordinal))
            {
                continue;
            }

            open++;
            // "to D100 as TDV2200": the machine is a name from the reachable table, the terminal an
            // emulator RetroTerm has.
            Match target = Regex.Match(heading, " to ([A-Za-z0-9_-]+) as ([A-Za-z0-9]+)");
            if (!target.Success)
            {
                problems.Append(heading).Append(": the heading must say \"to <machine> as <terminal>\"\n");
            }
            else
            {
                if (!sheet.Contains("| `" + target.Groups[1].Value + "` |", StringComparison.Ordinal))
                {
                    problems.Append(heading).Append(": machine ").Append(target.Groups[1].Value)
                        .Append(" is not in the table of what is reachable\n");
                }
                if (Array.IndexOf(EmulatorFactory.AvailableEmulators, target.Groups[2].Value) < 0)
                {
                    problems.Append(heading).Append(": RetroTerm has no terminal ").Append(target.Groups[2].Value).Append('\n');
                }
            }

            if (!section.Contains("**Build:** " + build, StringComparison.Ordinal))
            {
                problems.Append(heading).Append(": no line \"**Build:** ").Append(build)
                    .Append("\" naming the published exe Ronny will run\n");
            }
        }

        Assert.True(open > 0 || problems.Length == 0, "no open session");
        Assert.True(problems.Length == 0, problems.ToString());
    }

    [Fact]
    public void ThePublishedExeWasBuiltFromTheCodeInTheCheckout()
    {
        string root = RepoRoot();
        string build = PublishedBuild(root);
        int plus = build.IndexOf('+');
        Assert.True(plus > 0, "the published exe's version names no commit: " + build);
        string commit = build.Substring(plus + 1);

        // Nothing under src may differ between the commit the exe was built from and the checkout,
        // committed or not.
        string changed = Git(root, "diff --name-only " + commit + " -- src");
        Assert.True(changed.Length == 0,
            "src\\publish\\RetroTerm.Desktop.exe (" + build + ") is older than the code; publish before a hand test. Changed since:\n"
            + changed);
    }

    // Null when the picture is fine, else what is wrong with it.
    private static string? CheckPicture(string[] folders, string name)
    {
        for (int f = 0; f < folders.Length; f++)
        {
            if (!Directory.Exists(folders[f]))
            {
                continue;
            }

            string[] found = Directory.GetFiles(folders[f], name);
            for (int i = 0; i < found.Length; i++)
            {
                if (HasSomethingOnIt(found[i]))
                {
                    return null;
                }
            }

            if (found.Length > 0)
            {
                return "is there but empty or not a picture";
            }
        }

        return "is missing";
    }

    // A picture that is there and is a picture: not zero bytes, and a PNG that decodes to a size.
    // Deliberately NOT "more than one colour": some cases show a picture that is blank on purpose
    // (attribute-hidden.png, softfont-undefined.png - their tests prove nothing is drawn), so a
    // blank picture can be the right one. A GIF is only checked for size.
    private static bool HasSomethingOnIt(string path)
    {
        if (new FileInfo(path).Length == 0)
        {
            return false;
        }
        if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        using SKBitmap? bitmap = SKBitmap.Decode(path);
        return bitmap != null && bitmap.Width > 0 && bitmap.Height > 0;
    }

    // The published exe's product version, such as 1.10.26.12+74d0ea1402ad... (version + commit).
    private static string PublishedBuild(string root)
    {
        string exe = Path.Combine(root, "src", "publish", "RetroTerm.Desktop.exe");
        Assert.True(File.Exists(exe), "nothing published: " + exe + " is missing; run src\\tools\\build-release.bat");
        return FileVersionInfo.GetVersionInfo(exe).ProductVersion ?? "";
    }

    private static string Git(string root, string arguments)
    {
        var start = new ProcessStartInfo("git", "-C \"" + root + "\" " + arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using Process process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, "git " + arguments + " failed: " + error);
        return output.Trim();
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
