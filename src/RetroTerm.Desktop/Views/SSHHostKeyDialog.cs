//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Desktop.Helpers;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// The question asked when an SSH host's key is unknown or has changed: trust it and connect, or
/// reject it.
/// </summary>
/// <remarks>
/// <para>
/// Until 27 September 2026 this was a LIGHT dialog - white window, hex-coded text and buttons
/// marked "Light theme" in the comments - inside a dark app, and its buttons vanished under the
/// mouse because their brushes sat on the Button rather than in a class. It then took every colour
/// from the theme.
/// </para>
/// <para>
/// Since 3 December 2026 it is RetroFrame's pop-up (UI style guide section 7): Trust and Reject,
/// Trust a danger button, and Enter presses Reject (DialogRequest.EnterButton), so a key is
/// never trusted by accident. The fingerprints go in RetroFrame's fixed-width box
/// (DialogRequest.Code), which can be selected and copied to check against the host. A changed
/// key is asked as an error (the fault colour), an unknown one as a question.
/// </para>
/// </remarks>
public static class SSHHostKeyDialog
{
    /// <summary>
    /// The words of the button that trusts the key and connects.
    /// </summary>
    public const string TrustWords = "Trust";

    /// <summary>
    /// The words of the way out, which Enter and Esc both press.
    /// </summary>
    public const string RejectWords = "Reject";

    /// <summary>
    /// The question as RetroFrame's pop-up asks it.
    /// </summary>
    /// <param name="host">
    /// The host name.
    /// </param>
    /// <param name="port">
    /// The port.
    /// </param>
    /// <param name="fingerprint">
    /// The key's SHA-256 fingerprint.
    /// </param>
    /// <param name="fingerprintMD5">
    /// The key's MD5 fingerprint.
    /// </param>
    /// <param name="knownFingerprint">
    /// The SHA-256 fingerprint known before for this host, or null when the host is new.
    /// </param>
    /// <returns>
    /// The request: Trust, then Reject; Enter on Reject.
    /// </returns>
    internal static DialogRequest Request(string host, int port, string fingerprint, string fingerprintMD5, string? knownFingerprint)
    {
        bool isChanged = !string.IsNullOrEmpty(knownFingerprint);
        var code = new StringBuilder();
        // Each label on a line of its own and each fingerprint on the next: a SHA-256
        // fingerprint is 43 characters and an MD5 one 47, which fit the box's width alone but
        // wrapped in the middle beside a label.
        if (isChanged)
        {
            code.Append("Known SHA256:\n").Append(knownFingerprint).Append('\n');
            code.Append("New SHA256:\n").Append(fingerprint).Append('\n');
            code.Append("New MD5:\n").Append(fingerprintMD5);
        }
        else
        {
            code.Append("SHA256:\n").Append(fingerprint).Append('\n');
            code.Append("MD5:\n").Append(fingerprintMD5);
        }

        return new DialogRequest
        {
            AppName = ErrorDialogHelper.AppName,
            Kind = isChanged ? DialogKind.Error : DialogKind.Question,
            Heading = isChanged
                ? "The host key for " + host + ":" + port + " has changed"
                : "Trust the unknown host key of " + host + ":" + port + "?",
            Text = isChanged
                ? "This could mean someone is between you and the host. Trust the new key only if you know why it changed."
                : "This host has not been seen before. Check the fingerprint with the host's owner before you trust it.",
            Code = code.ToString(),
            Buttons = new[] { TrustWords },
            Cancel = RejectWords,
            EnterButton = RejectWords,
            Danger = true,
        };
    }

    /// <summary>
    /// Asks whether to trust an SSH host key.
    /// </summary>
    /// <param name="parent">
    /// The window it belongs to.
    /// </param>
    /// <param name="host">
    /// The host name.
    /// </param>
    /// <param name="port">
    /// The port.
    /// </param>
    /// <param name="fingerprint">
    /// The key's SHA-256 fingerprint.
    /// </param>
    /// <param name="fingerprintMD5">
    /// The key's MD5 fingerprint.
    /// </param>
    /// <param name="knownFingerprint">
    /// The SHA-256 fingerprint known before for this host, or null when the host is new.
    /// </param>
    /// <returns>
    /// True when the user chose Trust; false for Reject or a closed pop-up.
    /// </returns>
    public static async Task<bool> ShowConfirmationAsync(
        Window parent,
        string host,
        int port,
        string fingerprint,
        string fingerprintMD5,
        string? knownFingerprint = null)
    {
        string? answer = await Dialogs.AskAsync(parent, Request(host, port, fingerprint, fingerprintMD5, knownFingerprint)).ConfigureAwait(true);
        return answer == TrustWords;
    }
}
