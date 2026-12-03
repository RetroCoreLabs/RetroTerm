//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The three questions where Enter must NOT press the main action (3 December 2026): replacing a
/// file, starting an ND machine over OPCOM, and trusting an unknown SSH host key. All three are
/// RetroFrame's pop-ups with DialogRequest.EnterButton on the safe button; the SSH fingerprints
/// sit in RetroFrame's fixed-width box (DialogRequest.Code).
/// </summary>
[Collection("Avalonia")]
public class SafeEnterPopupsTests
{
    [AvaloniaFact]
    public async Task AnUnknownSshKeyIsTrustOrRejectAndEnterRejects()
    {
        var owner = new Window { Width = 700, Height = 500 };
        owner.Show();
        try
        {
            Task<bool> answer = SSHHostKeyDialog.ShowConfirmationAsync(owner, "nd100.example", 22, "abc123SHA", "aa:bb:cc");
            Dispatcher.UIThread.RunJobs();
            DialogWindow pop = Dialogs.Open[Dialogs.Open.Count - 1];
            Assert.Equal(DialogKind.Question, pop.Kind);
            Assert.Contains("nd100.example:22", pop.Heading);
            Assert.Equal(new[] { "Trust", "Reject" }, pop.ButtonWords);
            Assert.True(FindButton(pop, "Dialog_Reject").IsDefault, "Enter does not reject the key");
            Assert.False(FindButton(pop, "Dialog_Trust").IsDefault, "Enter would trust the key");

            // The fingerprints are in the fixed-width box, both of them.
            DialogRequest request = SSHHostKeyDialog_Request("abc123SHA", "aa:bb:cc", null);
            Assert.Contains("SHA256:\nabc123SHA", request.Code);
            Assert.Contains("MD5:\naa:bb:cc", request.Code);
            Assert.True(request.Danger, "Trust is not a danger button");

            Assert.True(pop.Press("Reject"));
            Assert.False(await answer);

            answer = SSHHostKeyDialog.ShowConfirmationAsync(owner, "nd100.example", 22, "abc123SHA", "aa:bb:cc");
            Dispatcher.UIThread.RunJobs();
            Assert.True(Dialogs.Open[Dialogs.Open.Count - 1].Press("Trust"));
            Assert.True(await answer);
        }
        finally
        {
            owner.Close();
        }
    }

    [AvaloniaFact]
    public void AChangedSshKeyIsAskedAsAnErrorWithBothFingerprints()
    {
        DialogRequest request = SSHHostKeyDialog_Request("newSHA", "11:22", "oldSHA");
        Assert.Equal(DialogKind.Error, request.Kind);
        Assert.Contains("has changed", request.Heading);
        Assert.Contains("Known SHA256:\noldSHA", request.Code);
        Assert.Contains("New SHA256:\nnewSHA", request.Code);
        Assert.Equal("Reject", request.EnterButton);
    }

    // Pictures to look at: the three questions in the dark and the light theme.
    [AvaloniaFact]
    public void TheThreeQuestionsAreDrawnInTheDarkAndTheLightTheme()
    {
        string[] names = { "dark", "light" };
        var owner = new Window { Width = 800, Height = 600 };
        owner.Show();
        try
        {
            for (int t = 0; t < names.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(t == 0 ? BuiltInThemes.Dark : BuiltInThemes.Light, persist: false);
                Dispatcher.UIThread.RunJobs();

                Task<ExistingPcFile> replace = ConfirmReplaceDialog.AskExistingAsync(owner, @"The PC file C:\temp\back.txt is already there. Replace it, or append the data set to its end?");
                Draw("popup-replace-" + names[t]);

                Task<string?> start = Dialogs.AskAsync(owner, OpcomDebugWindow.BuildStartConfirmationRequest(0x0204));
                Draw("popup-opcom-start-" + names[t]);

                Task<bool> unknown = SSHHostKeyDialog.ShowConfirmationAsync(owner, "nd100.example", 22, "nThbg6kXUpJWGl7E1IGOCspRomTxdCARLviKw6E5SY8", "12:34:56:78:9a:bc:de:f0:12:34:56:78:9a:bc:de:f0");
                Draw("popup-ssh-unknown-" + names[t]);

                Task<bool> changed = SSHHostKeyDialog.ShowConfirmationAsync(owner, "nd100.example", 22, "nThbg6kXUpJWGl7E1IGOCspRomTxdCARLviKw6E5SY8", "12:34:56:78:9a:bc:de:f0:12:34:56:78:9a:bc:de:f0", "Bq3Kq8fZ0sV1x2wY7uJmLpQr9TnE4cHdA6gWkOiS5Ue");
                Draw("popup-ssh-changed-" + names[t]);
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            owner.Close();
        }
    }

    // Captures the newest pop-up and closes it with its way out.
    private static void Draw(string name)
    {
        Dispatcher.UIThread.RunJobs();
        DialogWindow pop = Dialogs.Open[Dialogs.Open.Count - 1];
        using (RenderedScreenshot? shot = RenderedScreenshot.CaptureWindow(pop, name, saveZoom: 1))
            Assert.NotNull(shot);
        pop.Close();
        Dispatcher.UIThread.RunJobs();
    }

    private static DialogRequest SSHHostKeyDialog_Request(string fingerprint, string md5, string? known) =>
        SSHHostKeyDialog.Request("nd100.example", 22, fingerprint, md5, known);

    private static Button FindButton(Window dialog, string name)
    {
        var all = new System.Collections.Generic.List<ILogical>(dialog.GetLogicalDescendants());
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is Button b && b.Name == name) return b;
        }

        throw new System.InvalidOperationException("the pop-up has no button called " + name);
    }
}
