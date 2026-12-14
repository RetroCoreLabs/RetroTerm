//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using RetroTerm.Core.Protocols.Net;

namespace RetroTerm.Desktop.Helpers;

/// <summary>
/// The serial ports this computer has now, for the port dropdowns of Quick Connect and Manage
/// Connections.
/// </summary>
public static class SerialPortList
{
    /// <summary>
    /// Gets or sets what reports the ports. Tests put their own list here, because a build machine
    /// has none; null reads the real ones.
    /// </summary>
    internal static Func<string[]>? SourceForTesting { get; set; }

    /// <summary>
    /// Reads the ports, each once, in number order: COM3 before COM10.
    /// </summary>
    /// <param name="problem">
    /// Receives why the ports could not be read, or null.
    /// </param>
    /// <returns>
    /// The port names; empty when there are none or they could not be read.
    /// </returns>
    public static string[] Read(out string? problem)
    {
        problem = null;
        string[] found;
        try
        {
            found = SourceForTesting != null ? SourceForTesting() : SerialConnection.GetAvailablePorts();
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException
            or System.ComponentModel.Win32Exception or PlatformNotSupportedException)
        {
            problem = "The serial ports could not be read: " + ex.Message;
            return Array.Empty<string>();
        }

        // The system gives them in no order, and may name one twice.
        var ports = new List<string>(found.Length);
        for (int i = 0; i < found.Length; i++)
        {
            if (!ports.Contains(found[i])) ports.Add(found[i]);
        }

        ports.Sort(Compare);
        return ports.ToArray();
    }

    // By the text before the number at the end, then by that number.
    private static int Compare(string a, string b)
    {
        int aDigits = DigitsStart(a);
        int bDigits = DigitsStart(b);
        int byText = string.Compare(a, 0, b, 0, Math.Max(aDigits, bDigits), StringComparison.OrdinalIgnoreCase);
        if (aDigits != bDigits || byText != 0)
        {
            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        bool aNumber = long.TryParse(a.AsSpan(aDigits), out long aValue);
        bool bNumber = long.TryParse(b.AsSpan(bDigits), out long bValue);
        return aNumber && bNumber ? aValue.CompareTo(bValue) : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private static int DigitsStart(string name)
    {
        int at = name.Length;
        while (at > 0 && char.IsAsciiDigit(name[at - 1])) at--;
        return at;
    }
}
