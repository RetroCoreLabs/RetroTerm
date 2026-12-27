//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RetroTerm.Core.Scripting;

/// <summary>
/// How a password typed into a field the screen does not show is kept in a recorded script.
/// </summary>
public enum SecretStorage
{
    /// <summary>
    /// Windows Data Protection for the current Windows user, then base64: only that user, logged in
    /// on that Windows, can read it back.
    /// </summary>
    Windows,

    /// <summary>
    /// Each UTF-8 byte XOR 127, then base64. Anyone with the script can undo it; kept only when the
    /// user has been warned and allowed it.
    /// </summary>
    Xor127,

    /// <summary>
    /// Not kept at all: the script asks for the password when it runs.
    /// </summary>
    Ask,
}

/// <summary>
/// Asks the person at the screen for a password while a script runs (SENDSECRET ask=). The window
/// sets <see cref="ScriptSecret.Prompt"/> to one that shows a dialog with the text hidden.
/// </summary>
public interface ISecretPrompt
{
    /// <summary>
    /// Asks for a password.
    /// </summary>
    /// <param name="question">
    /// What to ask, as the script gives it.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the question.
    /// </param>
    /// <returns>
    /// The password, or null when the person cancelled.
    /// </returns>
    Task<string?> AskAsync(string question, CancellationToken cancellationToken);
}

/// <summary>
/// The rule for passwords in recorded scripts, decided by Ronny on 27 December 2026: on Windows,
/// Windows Data Protection; on every other system, warn that the storage is unsafe and ask whether
/// to allow it - allowed, XOR 127 then base64; not allowed, no password is kept and the script
/// asks for it when it runs (PLAN.md Q5a2).
/// </summary>
public static class ScriptSecret
{
    /// <summary>
    /// Gets or sets who answers SENDSECRET ask= while a script runs; null when nobody can (a test,
    /// or a host with no window), and then that line fails and says so.
    /// </summary>
    public static ISecretPrompt? Prompt { get; set; }

    /// <summary>
    /// Gets a value indicating whether this system has Windows Data Protection.
    /// </summary>
    public static bool HasWindowsProtection => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    /// <summary>
    /// Keeps a password with Windows Data Protection for the current user.
    /// </summary>
    /// <param name="secret">
    /// The password.
    /// </param>
    /// <returns>
    /// The protected bytes in base64.
    /// </returns>
    /// <exception cref="PlatformNotSupportedException">
    /// Thrown when this is not Windows.
    /// </exception>
    public static string ProtectForWindows(string secret)
    {
        if (secret == null) throw new ArgumentNullException(nameof(secret));
        if (!HasWindowsProtection)
        {
            throw new PlatformNotSupportedException("Windows Data Protection is only on Windows");
        }

        byte[] plain = Encoding.UTF8.GetBytes(secret);
        try
        {
            return Convert.ToBase64String(ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser));
        }
        finally
        {
            Array.Clear(plain, 0, plain.Length);
        }
    }

    /// <summary>
    /// Reads back a password kept by <see cref="ProtectForWindows"/>.
    /// </summary>
    /// <param name="stored">
    /// The base64 text from the script.
    /// </param>
    /// <param name="secret">
    /// The password, or null when it could not be read.
    /// </param>
    /// <param name="why">
    /// Why it could not be read, in words, or null.
    /// </param>
    /// <returns>
    /// True when the password was read.
    /// </returns>
    public static bool TryReadWindows(string stored, out string? secret, out string? why)
    {
        secret = null;
        if (!HasWindowsProtection)
        {
            why = "the password was kept with Windows Data Protection, and this system is not Windows";
            return false;
        }

        byte[] data;
        try
        {
            data = Convert.FromBase64String(stored ?? string.Empty);
        }
        catch (FormatException)
        {
            why = "the stored password is not base64";
            return false;
        }

        try
        {
            byte[] plain = ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);
            secret = Encoding.UTF8.GetString(plain);
            Array.Clear(plain, 0, plain.Length);
            why = null;
            return true;
        }
        catch (CryptographicException)
        {
            why = "the password was kept for another Windows user or another computer, so it cannot be read here";
            return false;
        }
    }

    /// <summary>
    /// Keeps a password the unsafe way: each UTF-8 byte XOR 127, then base64.
    /// </summary>
    /// <param name="secret">
    /// The password.
    /// </param>
    /// <returns>
    /// The base64 text.
    /// </returns>
    public static string ProtectWithXor127(string secret)
    {
        if (secret == null) throw new ArgumentNullException(nameof(secret));
        byte[] bytes = Encoding.UTF8.GetBytes(secret);
        Xor127(bytes);
        string text = Convert.ToBase64String(bytes);
        Array.Clear(bytes, 0, bytes.Length);
        return text;
    }

    /// <summary>
    /// Reads back a password kept by <see cref="ProtectWithXor127"/>.
    /// </summary>
    /// <param name="stored">
    /// The base64 text from the script.
    /// </param>
    /// <param name="secret">
    /// The password, or null when the text is not base64.
    /// </param>
    /// <returns>
    /// True when the password was read.
    /// </returns>
    public static bool TryReadXor127(string stored, out string? secret)
    {
        secret = null;
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(stored ?? string.Empty);
        }
        catch (FormatException)
        {
            return false;
        }

        Xor127(bytes);
        secret = Encoding.UTF8.GetString(bytes);
        Array.Clear(bytes, 0, bytes.Length);
        return true;
    }

    private static void Xor127(byte[] bytes)
    {
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)(bytes[i] ^ 127);
        }
    }
}
