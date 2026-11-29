//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Terminal.Emulators.Tektronix;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Core.Terminal.Profiles;

namespace RetroTerm.Core.Configuration;

/// <summary>
/// Factory for creating terminal emulators based on configuration
/// </summary>
public static class EmulatorFactory
{
    /// <summary>
    /// Available emulator types
    /// </summary>
    public static readonly string[] AvailableEmulators =
    {
        "VT100",
        "VT220",
        "TDV1200",
        "TDV2215",
        "TDV2200",
        "TEK4014",
        "VT52",
        "VT102",
        "VT240",
        "VT320",
        "VT340",
        "VT420",
        "XTERM",
        "XTERM-256COLOR"
    };

    /// <summary>
    /// Creates a terminal emulator based on configuration
    /// </summary>
    public static TerminalEmulatorBase CreateEmulator(HostConfiguration configuration)
    {
        if (configuration == null)
            throw new ArgumentNullException(nameof(configuration));

        return configuration.EmulatorType.ToUpperInvariant() switch
        {
            "VT100" => new VT100Emulator(configuration.Width, configuration.Height, configuration.MaxScrollback),

            // A generic ANSI/ECMA-48 terminal. No subclass: it differs from VT100 only in identity
            // and capabilities, which is exactly what a profile is for.
            "ANSI" => new Ecma48Emulator(TerminalProfile.Ansi, configuration.Width, configuration.Height, configuration.MaxScrollback),

            // A VT220 that says so. This used to build a VT100 answering as a VT100, because the
            // VT220 extensions were not implemented and a truthful VT100 beat a name it could not
            // live up to. Selective erase and DECCOLM have since landed, so the identity is now
            // one this terminal can back up - and its DA reply lists those two extensions and no
            // others. Soft character sets, DECUDK and the wider national sets are still absent, so
            // they are still absent from what it claims.
            "VT220" => new Ecma48Emulator(TerminalProfile.VT220, configuration.Width, configuration.Height, configuration.MaxScrollback),
            "TDV1200" => new TDV1200Emulator(configuration.Width, configuration.Height, configuration.MaxScrollback),
            "TDV2215" => new TDV2215Emulator(configuration.Width, configuration.Height, configuration.MaxScrollback),
            "TDV2200" => new TDV2200Emulator(configuration.Width, configuration.Height, configuration.MaxScrollback),

            // The VT102: a VT100 that can insert and delete. All four editing sequences are in the
            // base already, so this is the identity rather than new behaviour - and a host that
            // recognises the DA will use them instead of redrawing whole lines.
            "VT102" => new Ecma48Emulator(TerminalProfile.VT102, configuration.Width, configuration.Height, configuration.MaxScrollback),

            // The VT52: the terminal before ANSI, whose escapes are a bare ESC and one letter.
            // It needs a class of its own because those are not CSI sequences at all.
            "VT52" => new Vt52Emulator(configuration.Width, configuration.Height, configuration.MaxScrollback),

            // The VT240: a VT220 with ReGIS, on what was a monochrome screen. Pair it with a
            // single-phosphor theme and the drawing collapses to the phosphor with the text.
            "VT240" => new Ecma48Emulator(TerminalProfile.VT240, configuration.Width, configuration.Height, configuration.MaxScrollback),

            // The VT320: the VT300-series TEXT terminal. It differs from the VT340 by not having
            // graphics, and from the VT220 by page memory and by saying it is service class 63 -
            // which is DEC's own number for the VT300 family, from the VT330/VT340 manual.
            "VT320" => new Ecma48Emulator(TerminalProfile.VT320, configuration.Width, configuration.Height, configuration.MaxScrollback),

            // The VT340: a VT300-series terminal with Sixel graphics, which is the machine that
            // feature comes from. No subclass - it differs from the others in identity and
            // capabilities, which is what a profile is for.
            "VT340" => new Ecma48Emulator(TerminalProfile.VT340, configuration.Width, configuration.Height, configuration.MaxScrollback),

            // The VT420: the VT400 series, whose one addition here is left and right margins.
            "VT420" => new Ecma48Emulator(TerminalProfile.VT420, configuration.Width, configuration.Height, configuration.MaxScrollback),

            // xterm. No subclass: it differs from the VT100 in identity and capabilities, which is
            // what a profile is for. The two entries differ only in the name that reaches the host,
            // and that name is what picks the terminfo entry there.
            "XTERM" => new Ecma48Emulator(TerminalProfile.Xterm, configuration.Width, configuration.Height, configuration.MaxScrollback),
            "XTERM-256COLOR" => new Ecma48Emulator(TerminalProfile.Xterm256, configuration.Width, configuration.Height, configuration.MaxScrollback),

            // The Tektronix 4014 as itself, rather than as the half of a TDV2200 nobody could reach
            // without picking a Norwegian terminal first.
            "TEK4014" => new Tek4014Emulator(configuration.Width, configuration.Height, configuration.MaxScrollback),

            // The IBM 3278 models 2 to 5. The class lives in RetroTerm.Ibm3270, which is net10.0
            // because the RetroIO 3270 packages are, so Core (netstandard2.1) cannot name it and
            // loads it by type name. It ignores the size settings: the model fixes the size (24 x 80,
            // 32 x 80, 43 x 80, 27 x 132) unless the connection has a larger screen of its own
            // (Ibm3270ScreenSize, which then announces IBM-DYNAMIC), and it needs a TN3270 connection, which hands over whole
            // records.
            // The other 3270 displays of Hercules' table (ConnectionFactory.Ibm3270Displays): the
            // 3279 models 2 to 5, the 3277-2, the 3179-2 and the 3180-2, the same class by name.
            "IBM-3278-2" or "IBM-3278-3" or "IBM-3278-4" or "IBM-3278-5"
                or "IBM-3279-2" or "IBM-3279-3" or "IBM-3279-4" or "IBM-3279-5"
                or "IBM-3277-2" or "IBM-3179-2" or "IBM-3180-2" => Create3270Display(configuration.EmulatorType.ToUpperInvariant(), configuration.Ibm3270ScreenSize),

            // The IBM 3287 printer: a TN3270 connection that answers IBM-3287-1 and prints what the
            // host writes; its tab shows the printer's state, not a host screen.
            "IBM-3287-1" => CreateByTypeName("RetroTerm.Ibm3270.Ibm3287PrinterEmulator, RetroTerm.Ibm3270"),

            // A Hercules 1403/3211 line printer on a socket (ConnectionFactory.LinePrinterTerminal):
            // a line printer connection's tab, showing the printer's state and the jobs printed.
            "IBM-1403" => CreateByTypeName("RetroTerm.Ibm3270.LinePrinterEmulator, RetroTerm.Ibm3270"),
            _ => throw new NotSupportedException($"Emulator type '{configuration.EmulatorType}' is not supported")
        };
    }

    /// <summary>
    /// Creates the terminal a connection asks for: its type, its size and, for a 3278, its
    /// larger screen when it has one. Every way of opening a connection builds its terminal here
    /// (the desktop tab, the headless session host), so a screen saved with a connection cannot
    /// reach one of them and not the other.
    /// </summary>
    /// <param name="parameters">
    /// The connection.
    /// </param>
    /// <returns>
    /// The emulator.
    /// </returns>
    public static TerminalEmulatorBase CreateForConnection(RetroTerm.Core.Protocols.ConnectionFactory.ConnectionParameters parameters)
    {
        if (parameters == null) throw new ArgumentNullException(nameof(parameters));
        return CreateEmulator(new HostConfiguration
        {
            EmulatorType = parameters.EmulatorType,
            Width = parameters.Width,
            Height = parameters.Height,
            Ibm3270ScreenSize = parameters.Ibm3270ScreenSize
        });
    }

    /// <summary>
    /// Whether a tab's terminal must be replaced to become the one a connection asks for, or can
    /// be kept and reset.
    /// </summary>
    /// <remarks>
    /// A different class always needs a new one. So does a terminal whose screen is fixed when it
    /// is built (<see cref="IModelScreenTerminal"/>, the 3278) when the model or the screen
    /// differs: a reset keeps the screen, and until 24 November 2026 the desktop compared the
    /// class alone, so a model 2 tab reused for a model 5 connection kept its 80 x 24 screen.
    /// </remarks>
    /// <param name="current">
    /// The terminal the tab has.
    /// </param>
    /// <param name="wanted">
    /// The terminal the connection asks for.
    /// </param>
    /// <returns>
    /// True when the tab needs the new terminal.
    /// </returns>
    public static bool NeedsNewEmulator(TerminalEmulatorBase current, TerminalEmulatorBase wanted)
    {
        if (current == null) throw new ArgumentNullException(nameof(current));
        if (wanted == null) throw new ArgumentNullException(nameof(wanted));
        if (current.GetType() != wanted.GetType())
        {
            return true;
        }

        if (current is IModelScreenTerminal have && wanted is IModelScreenTerminal want)
        {
            return have.Model != want.Model
                || have.AlternateScreenColumns != want.AlternateScreenColumns
                || have.AlternateScreenRows != want.AlternateScreenRows;
        }

        return false;
    }

    /// <summary>
    /// Creates a terminal emulator with default settings
    /// </summary>
    public static TerminalEmulatorBase CreateEmulator(string emulatorType, int width = 80, int height = 24, int maxScrollback = 1000)
    {
        return CreateEmulator(new HostConfiguration
        {
            EmulatorType = emulatorType,
            Width = width,
            Height = height,
            MaxScrollback = maxScrollback
        });
    }

    /// <summary>
    /// Creates an emulator to REPLACE the one a session is running, sized the way that terminal
    /// should be.
    /// </summary>
    /// <remarks>
    /// <para><b>The size rule, in one place</b></para>
    /// A terminal whose geometry is part of what it is snaps to its own: a TDV2200 becomes 80 by 25
    /// and a 4014 becomes 74 by 35, whatever the previous terminal was. One that follows the window
    /// keeps the size already on screen, because the window is about to decide it again anyway.
    /// The line between the two is <c>TerminalFeatures.HostResize</c>, read off the profile that was
    /// just built - so there is no second list of "which terminals are fixed" to drift out of step
    /// with the profiles.
    /// This lives in the factory because the menu, the script command and the MCP tool all need the
    /// same answer, and a rule applied at three call sites is a rule that will be applied at two.
    /// </remarks>
    /// <param name="emulatorType">
    /// Terminal type to build.
    /// </param>
    /// <param name="currentWidth">
    /// Columns the session has now.
    /// </param>
    /// <param name="currentHeight">
    /// Rows the session has now.
    /// </param>
    /// <param name="maxScrollback">
    /// Scrollback lines; pass 0 to take the type's own default.
    /// </param>
    /// <returns>
    /// The new emulator, sized and ready to be handed to the session.
    /// </returns>
    public static TerminalEmulatorBase CreateForReplacement(string emulatorType, int currentWidth,
        int currentHeight, int maxScrollback = 0)
    {
        var (width, height) = GetRecommendedSize(emulatorType);
        int scrollback = maxScrollback > 0 ? maxScrollback : GetDefaultScrollback(emulatorType);

        var emulator = CreateEmulator(emulatorType, width, height, scrollback);

        if (emulator.Profile.Supports(TerminalFeatures.HostResize)
            && currentWidth > 0 && currentHeight > 0)
        {
            emulator.Resize(currentWidth, currentHeight);
        }

        return emulator;
    }

    /// <summary>
    /// Gets the default scrollback size for an emulator type
    /// </summary>
    public static int GetDefaultScrollback(string emulatorType)
    {
        return emulatorType.ToUpperInvariant() switch
        {
            "VT100" => 1000,
            "VT220" => 1000,
            "TDV1200" => 1500,
            "TDV2215" => 2500,
            "TDV2200" => 1800,

            // A storage tube has no scrollback at all - the tube IS the memory. The window this
            // runs in does, and 1000 lines is the ordinary default rather than a claim about the
            // hardware.
            "TEK4014" => 1000,
            "VT52" => 1000,
            "VT102" => 1000,
            "VT240" => 1000,
            "VT340" => 1000,
            "VT420" => 1000,
            "XTERM" => 1000,
            "XTERM-256COLOR" => 1000,
            _ => 1000
        };
    }

    /// <summary>
    /// The profile of a terminal type, without building an emulator to get at it.
    /// </summary>
    /// <remarks>
    /// One list, the same one <see cref="CreateEmulator(HostConfiguration)"/> builds from, so a
    /// type the factory can build always has a profile here and a type it cannot build throws
    /// the same way. Everything that used to be a per-type switch in this class (screen size,
    /// the Backspace default) is read off the profile now, so a new terminal is described in one
    /// place and nothing here has to be updated to know about it.
    /// </remarks>
    /// <param name="emulatorType">
    /// One of <see cref="AvailableEmulators"/>, or "ANSI"; case does not matter.
    /// </param>
    /// <returns>
    /// The shared, immutable profile for that terminal.
    /// </returns>
    public static TerminalProfile GetProfile(string emulatorType)
    {
        if (emulatorType == null) throw new ArgumentNullException(nameof(emulatorType));
        return emulatorType.ToUpperInvariant() switch
        {
            "VT100" => TerminalProfile.VT100,
            "ANSI" => TerminalProfile.Ansi,
            "VT220" => TerminalProfile.VT220,
            "TDV1200" => TDV1200Emulator.TdvProfile,
            "TDV2215" => TDV2215Emulator.TdvProfile,
            "TDV2200" => TDV2200Emulator.TdvProfile,
            "VT102" => TerminalProfile.VT102,
            "VT52" => TerminalProfile.VT52,
            "VT240" => TerminalProfile.VT240,
            "VT320" => TerminalProfile.VT320,
            "VT340" => TerminalProfile.VT340,
            "VT420" => TerminalProfile.VT420,
            "XTERM" => TerminalProfile.Xterm,
            "XTERM-256COLOR" => TerminalProfile.Xterm256,
            "TEK4014" => TerminalProfile.Tek4014,
            _ => throw new NotSupportedException($"Emulator type '{emulatorType}' is not supported")
        };
    }

    /// <summary>
    /// The screen size a terminal type should be given when it is created or chosen: the
    /// profile's own <see cref="TerminalProfile.Columns"/> and <see cref="TerminalProfile.Rows"/>.
    /// </summary>
    /// <remarks>
    /// Until 27 September 2026 this was its own switch, which said 24 rows for the TDV1200 with
    /// no citation, and was asked by only one of the nine places that pick a terminal type. See
    /// the remarks on <see cref="TerminalProfile.Columns"/>. An unknown type answers 80 by 24
    /// rather than throwing, because callers pass whatever a saved file or a script said.
    /// </remarks>
    /// <param name="emulatorType">
    /// The terminal type by name, as in <see cref="AvailableEmulators"/>; case does not matter.
    /// </param>
    /// <returns>
    /// Columns and rows for that terminal, or 80 by 24 for a name this build does not know.
    /// </returns>
    public static (int width, int height) GetRecommendedSize(string emulatorType)
    {
        // A 3278 model has no profile here (its class is in RetroTerm.Ibm3270); its screen comes
        // from the model table. Until 23 November 2026 every model answered 80 x 24, so a saved
        // model 5 connection stored a size it never had.
        for (int i = 0; i < RetroTerm.Core.Protocols.ConnectionFactory.Ibm3270Displays.Length; i++)
        {
            if (string.Equals(emulatorType, RetroTerm.Core.Protocols.ConnectionFactory.Ibm3270Displays[i], StringComparison.OrdinalIgnoreCase)
                && TerminalSizeChoices.TryParse(RetroTerm.Core.Protocols.ConnectionFactory.Ibm3270DisplaySizes[i], out int columns, out int rows))
            {
                return (columns, rows);
            }
        }

        try
        {
            var profile = GetProfile(emulatorType);
            return (profile.Columns, profile.Rows);
        }
        catch (NotSupportedException)
        {
            return (80, 24);
        }
    }

    /// <summary>
    /// Whether Backspace sends DEL on this terminal type when the connection has not chosen.
    /// </summary>
    /// <remarks>
    /// Read from the profile's <see cref="TerminalProfile.BackspaceSendsDel"/>: true for every TDV,
    /// false for the rest. An unknown type answers false, which is what this program always sent.
    /// </remarks>
    /// <param name="emulatorType">
    /// The terminal type by name, as in <see cref="AvailableEmulators"/>; case does not matter.
    /// </param>
    /// <returns>
    /// True when Backspace should send DEL (0x7F), false when it should send BS (0x08).
    /// </returns>
    public static bool GetDefaultBackspaceSendsDel(string emulatorType)
    {
        try
        {
            return GetProfile(emulatorType).BackspaceSendsDel;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Validates that an emulator type is supported
    /// </summary>
    /// <param name="emulatorType">
    /// Type name to test; null/unknown simply returns false.
    /// </param>
    public static bool IsSupported(string? emulatorType)
    {
        return Array.Exists(AvailableEmulators, e =>
            e.Equals(emulatorType, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// A terminal name in any case written the one way the program spells it: the entry in
    /// <see cref="AvailableEmulators"/>, or a 3270 name from ConnectionFactory (Ibm3270Displays,
    /// Ibm3287). CONNSAVE stores this and the Manage Connections window reads it, so "vt220" typed
    /// to a command is the "VT220" the window's terminal box selects (BUGS.md B25).
    /// </summary>
    /// <param name="emulatorType">
    /// The name as typed or stored.
    /// </param>
    /// <returns>
    /// The program's spelling, or the text unchanged when it names no terminal this program knows
    /// (nothing is invented for a name nobody can build).
    /// </returns>
    public static string? CanonicalName(string? emulatorType)
    {
        if (emulatorType == null) return null;
        for (int i = 0; i < AvailableEmulators.Length; i++)
        {
            if (string.Equals(AvailableEmulators[i], emulatorType, StringComparison.OrdinalIgnoreCase))
                return AvailableEmulators[i];
        }
        var models = RetroTerm.Core.Protocols.ConnectionFactory.Ibm3270Displays;
        for (int i = 0; i < models.Length; i++)
        {
            if (string.Equals(models[i], emulatorType, StringComparison.OrdinalIgnoreCase))
                return models[i];
        }
        if (string.Equals(RetroTerm.Core.Protocols.ConnectionFactory.Ibm3287, emulatorType, StringComparison.OrdinalIgnoreCase))
            return RetroTerm.Core.Protocols.ConnectionFactory.Ibm3287;
        if (string.Equals(RetroTerm.Core.Protocols.ConnectionFactory.LinePrinterTerminal, emulatorType, StringComparison.OrdinalIgnoreCase))
            return RetroTerm.Core.Protocols.ConnectionFactory.LinePrinterTerminal;
        return emulatorType;
    }

    /// <summary>
    /// Creates an emulator whose class lives in an assembly Core cannot reference (a net10.0
    /// project), by its assembly-qualified type name. Fails loudly when the assembly is missing.
    /// </summary>
    /// <param name="assemblyQualifiedName">
    /// "Namespace.Type, Assembly".
    /// </param>
    /// <returns>
    /// The emulator, made with its parameterless constructor.
    /// </returns>
    private static TerminalEmulatorBase CreateByTypeName(string assemblyQualifiedName)
    {
        var type = Type.GetType(assemblyQualifiedName)
            ?? throw new InvalidOperationException($"Emulator type '{assemblyQualifiedName}' not found. Is its assembly shipped with the app?");
        return Activator.CreateInstance(type) as TerminalEmulatorBase
            ?? throw new InvalidOperationException($"'{assemblyQualifiedName}' is not a TerminalEmulatorBase.");
    }

    // A 3270 display by name (ConnectionFactory.Ibm3270Displays): its own screen, or a larger one,
    // held to the emulator's own limits (ConnectionFactory.CheckIbm3270ScreenSize) and refused by
    // name before the constructor is reached, so the reason is not buried in a
    // TargetInvocationException.
    private static TerminalEmulatorBase Create3270Display(string display, string? screenSize)
    {
        const string name = "RetroTerm.Ibm3270.Ibm3270Emulator, RetroTerm.Ibm3270";
        var type = Type.GetType(name)
            ?? throw new InvalidOperationException($"Emulator type '{name}' not found. Is its assembly shipped with the app?");
        if (string.IsNullOrWhiteSpace(screenSize))
        {
            return Activator.CreateInstance(type, display) as TerminalEmulatorBase
                ?? throw new InvalidOperationException($"'{name}' is not a TerminalEmulatorBase.");
        }

        string? problem = RetroTerm.Core.Protocols.ConnectionFactory.CheckIbm3270ScreenSize(display, screenSize, out int columns, out int rows);
        if (problem != null)
        {
            throw new ArgumentException("screen size " + screenSize + ": " + problem, nameof(screenSize));
        }

        return Activator.CreateInstance(type, display, columns, rows) as TerminalEmulatorBase
            ?? throw new InvalidOperationException($"'{name}' is not a TerminalEmulatorBase.");
    }
}
