//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

using RetroTerm.Core;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Desktop;

/// <summary>
/// The text of Help, About (the last section of the Settings tab).
/// </summary>
/// <remarks>
/// <para><b>Made from the program, not typed in</b></para>
/// Until 20 December 2026 the text was written by hand and had gone stale: it listed six
/// terminals ("VT100, VT220, TDV1200, TDV2215, TDV2200, ANSI" - there is no ANSI terminal type,
/// and VT52, VT102, VT240 to VT420, xterm, Tektronix, the IBM 3270 displays and both printers
/// were missing), three protocols (Serial, TN3270, the OPCOM simulator and the line printer
/// missing) and no .NET version. Ronny: "analyse the about box text and make it better" and
/// "i dont think it lists all correct supports, protocols and features". The terminals and the
/// protocols are now read from EmulatorFactory and ConnectionFactory, the lists every dialog
/// uses; the .NET and Avalonia versions are read from the program itself and from the build
/// stamp. Only the features are written here, and each was checked in the source on that day.
/// </remarks>
public static class AboutText
{
    /// <summary>
    /// The whole text, one fact or list per line.
    /// </summary>
    /// <returns>
    /// The text for the About section.
    /// </returns>
    public static string Build()
    {
        var sb = new StringBuilder(2048);
        string nl = Environment.NewLine;

        sb.Append("RetroTerm ").Append(BuildInfo.Version).Append(nl);
        sb.Append("Connecting today's machines to yesterday's systems").Append(nl);
        sb.Append(nl);

        sb.Append("Terminals").Append(nl).Append(Terminals(nl));
        sb.Append(nl);
        sb.Append("Connections: ").Append(Protocols()).Append(nl);
        sb.Append(nl);

        sb.Append("Features:").Append(nl);
        for (int i = 0; i < Features.Length; i++)
        {
            sb.Append("  - ").Append(Features[i]).Append(nl);
        }

        sb.Append(nl);
        sb.Append("Build").Append(nl);
        sb.Append("  Commit ").Append(BuildIdentity.Commit);
        if (!string.Equals(BuildIdentity.Branch, "unknown", StringComparison.Ordinal))
        {
            sb.Append(" on ").Append(BuildIdentity.Branch);
        }

        if (BuildIdentity.IsDirty) sb.Append(" (uncommitted changes)");
        sb.Append(nl);
        sb.Append("  Built ").Append(BuildInfo.BuildDateTimeString).Append(nl);
        sb.Append("  Built for ").Append(TargetFramework()).Append(" with the .NET SDK ").Append(BuildIdentity.DotNetSdk).Append(nl);
        sb.Append("  Running on ").Append(RuntimeInformation.FrameworkDescription)
            .Append(", ").Append(RuntimeInformation.OSDescription)
            .Append(' ').Append(RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()).Append(nl);
        sb.Append("  User interface: Avalonia ").Append(AvaloniaVersion()).Append(nl);
        sb.Append(nl);

        sb.Append(BuildInfo.Copyright).Append(nl);
        sb.Append("RetroCore Labs - github.com/RetroCoreLabs/RetroTerm (MIT licence)");
        return sb.ToString();
    }

    /// <summary>
    /// The features, one line each. Checked in the source on 20 December 2026: each names
    /// something that is built, not something planned.
    /// </summary>
    private static readonly string[] Features =
    {
        "Graphics: Tektronix 4014, ReGIS, Sixel and the TDV 2200 graphics board",
        "TDV keyboard as on the real 4580, with a virtual keyboard and key bindings; Keyboard, Key Reference made from the key map",
        "IBM 3270: fields, PF and PA keys, EBCDIC code pages, IND$FILE file transfer, mvsMF host files and jobs",
        "Printers: IBM 3287 and the Hercules line printer, to text, PDF (plain or tractor-feed paper) or the system printer",
        "File transfer with Kermit",
        "Telnet and TN3270 over TLS; SSH with host key check",
        "A serial line opens again by itself when its USB adapter comes back",
        "Scripts (.rts) with a script editor and console; every command is also an MCP tool for an AI assistant",
        "Protocol monitor, session recording, scrollback search",
        "Themes, colour schemes, tabs that can be popped out into their own window",
        "ND-100 gateway and OPCOM debugger for Norsk Data emulators",
    };

    // Every terminal type a connection can pick, one line per maker: the factory's list sorted
    // by its name, then the IBM 3270 display families and the two printers, which a TN3270
    // connection picks through its model. A type no maker line claims goes on "Other", so a new
    // one is never left out.
    private static string Terminals(string nl)
    {
        string[] makers = { "Norsk Data / Tandberg", "DEC", "xterm", "Tektronix", "Other" };
        var lines = new StringBuilder[makers.Length];
        for (int m = 0; m < makers.Length; m++) lines[m] = new StringBuilder(128);

        string[] types = EmulatorFactory.AvailableEmulators;
        for (int i = 0; i < types.Length; i++)
        {
            string type = types[i];
            int m = type.StartsWith("TDV", StringComparison.Ordinal) ? 0
                : type.StartsWith("VT", StringComparison.Ordinal) ? 1
                : type.StartsWith("XTERM", StringComparison.Ordinal) ? 2
                : type.StartsWith("TEK", StringComparison.Ordinal) ? 3
                : 4;
            if (lines[m].Length > 0) lines[m].Append(", ");
            lines[m].Append(type);
        }

        var sb = new StringBuilder(512);
        for (int m = 0; m < makers.Length; m++)
        {
            if (lines[m].Length == 0) continue;
            sb.Append("  ").Append(makers[m]).Append(": ").Append(lines[m]).Append(nl);
        }

        sb.Append("  IBM: ");
        string[] families = ConnectionFactory.Ibm3270DisplayFamilies;
        for (int i = 0; i < families.Length; i++)
        {
            sb.Append(families[i]).Append(", ");
        }

        sb.Append(ConnectionFactory.Ibm3287).Append(" printer, ");
        sb.Append(ConnectionFactory.LinePrinterTerminal).Append(" line printer").Append(nl);
        return sb.ToString();
    }

    // Every way to connect, in the order of the protocol list.
    private static string Protocols()
    {
        var sb = new StringBuilder(128);
        var all = (ConnectionFactory.ProtocolType[])Enum.GetValues(typeof(ConnectionFactory.ProtocolType));
        for (int i = 0; i < all.Length; i++)
        {
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(ProtocolName(all[i]));
        }

        return sb.ToString();
    }

    // A protocol as a person names it. A new protocol without a name here shows its own
    // identifier, so it is listed (not lost) and a test sees it.
    private static string ProtocolName(ConnectionFactory.ProtocolType protocol) => protocol switch
    {
        ConnectionFactory.ProtocolType.Telnet => "Telnet",
        ConnectionFactory.ProtocolType.SSH => "SSH",
        ConnectionFactory.ProtocolType.TN3270 => "TN3270 and TN3270E",
        ConnectionFactory.ProtocolType.Serial => "serial line",
        ConnectionFactory.ProtocolType.Gateway => "ND-100 gateway",
        ConnectionFactory.ProtocolType.OpcomSimulator => "OPCOM simulator",
        ConnectionFactory.ProtocolType.LinePrinter => "Hercules line printer socket",
        _ => protocol.ToString(),
    };

    // The .NET the program was built for, from its own TargetFramework attribute, for example
    // ".NET 10.0".
    private static string TargetFramework()
    {
        var attribute = typeof(AboutText).Assembly.GetCustomAttribute<TargetFrameworkAttribute>();
        if (attribute == null) return "unknown";
        return string.IsNullOrEmpty(attribute.FrameworkDisplayName) ? attribute.FrameworkName : attribute.FrameworkDisplayName!;
    }

    // The Avalonia version the program runs with.
    private static string AvaloniaVersion()
    {
        var version = typeof(Avalonia.Application).Assembly.GetName().Version;
        return version == null ? "unknown" : version.ToString(3);
    }
}
