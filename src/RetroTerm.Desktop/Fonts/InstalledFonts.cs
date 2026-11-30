//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using RetroTerm.Core.Configuration;

namespace RetroTerm.Desktop.Fonts;

/// <summary>
/// The fonts a connection can draw in besides the built-in ones (Ronny, 30 November 2026): every
/// MONOSPACED font installed on this computer, and font files (.ttf, .otf) the user loaded, which
/// are copied into RetroTerm's fonts folder (%APPDATA%\RetroTerm\fonts) so the connection keeps
/// working when the original file is moved.
/// </summary>
/// <remarks>
/// <para>
/// Monospaced is decided by measuring, not by a flag in the font: the letters "i" and "W" are laid
/// out at 20 pixels and must be the same width (to 1/100 of a pixel). That is the property the
/// terminal's grid needs, whatever the font calls itself.
/// </para>
/// <para>
/// A loaded file is read into one font collection of RetroTerm's own, registered with Avalonia's
/// font manager under <see cref="CollectionUri"/>, and drawn as the family
/// "fonts:RetroTermLoaded#name" (<see cref="AvaloniaFamilyFor"/>).
/// </para>
/// </remarks>
public sealed class InstalledFonts : IInstalledFontCatalogue
{
    /// <summary>
    /// The key of RetroTerm's collection of loaded font files.
    /// </summary>
    public static readonly Uri CollectionUri = new("fonts:RetroTermLoaded");

    // One collection for the whole process: Avalonia's font manager holds one collection per key.
    private static readonly LoadedFontCollection Collection = new();
    private static bool _registered;

    private readonly object _lock = new();
    private readonly string _folder;
    private List<string>? _monospaced;

    // Stored name ("file:x.ttf") to the family name inside the file, for the files read so far.
    private readonly Dictionary<string, string> _loadedFamilies = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The catalogue on a fonts folder. Tests pass a temporary one.
    /// </summary>
    /// <param name="folder">
    /// Where loaded font files are kept. It does not have to exist yet.
    /// </param>
    public InstalledFonts(string folder)
    {
        _folder = folder;
    }

    /// <summary>
    /// Gets the catalogue the application uses: the fonts folder under RetroTerm in the
    /// application-data folder.
    /// </summary>
    public static InstalledFonts Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RetroTerm", "fonts"));

    /// <summary>
    /// Gets the catalogue in use: the one TerminalFontChoices.Catalogue holds (tests put their
    /// own there), else <see cref="Default"/>.
    /// </summary>
    public static InstalledFonts Current => TerminalFontChoices.Catalogue as InstalledFonts ?? Default;

    /// <summary>Gets the folder loaded font files are copied into.</summary>
    public string Folder => _folder;

    /// <inheritdoc/>
    public IReadOnlyList<string> MonospacedFamilies
    {
        get
        {
            lock (_lock)
            {
                _monospaced ??= ListMonospaced();
                return _monospaced.ToArray();
            }
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> LoadedFiles
    {
        get
        {
            var names = new List<string>();
            if (!Directory.Exists(_folder))
            {
                return names;
            }

            string[] files = Directory.GetFiles(_folder);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
            {
                if (IsFontFile(files[i]) && CheckFont(TerminalFontChoices.FilePrefix + Path.GetFileName(files[i]), out _) == null)
                {
                    names.Add(TerminalFontChoices.FilePrefix + Path.GetFileName(files[i]));
                }
            }

            return names;
        }
    }

    /// <inheritdoc/>
    public string? CheckFont(string name, out string? canonical)
    {
        canonical = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return "no font named";
        }

        if (name.StartsWith(TerminalFontChoices.FilePrefix, StringComparison.OrdinalIgnoreCase))
        {
            string file = name.Substring(TerminalFontChoices.FilePrefix.Length).Trim();
            string? family = LoadedFamily(file, out string? problem);
            if (family == null)
            {
                return problem;
            }

            canonical = TerminalFontChoices.FilePrefix + file;
            return null;
        }

        IFontCollection system = Avalonia.Media.FontManager.Current.SystemFonts;
        for (int i = 0; i < system.Count; i++)
        {
            if (string.Equals(system[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                if (!CanBeNamed(system[i].Name))
                {
                    return "\"" + system[i].Name + "\" is installed, but its name cannot be read by the drawing library, so it cannot be drawn";
                }

                if (!IsMonospaced(system[i]))
                {
                    return "\"" + system[i].Name + "\" is not monospaced (its letters are not all the same width), and a terminal needs equal cells";
                }

                canonical = system[i].Name;
                return null;
            }
        }

        return "no font of that name is installed";
    }

    /// <summary>
    /// The family Avalonia draws a resolved font name with: the system font list for TrueType,
    /// RetroTerm's collection for a loaded file, the name itself for an installed family.
    /// </summary>
    /// <param name="font">
    /// The font as TerminalFontChoices.Resolve gives it (not a dot font).
    /// </param>
    /// <returns>
    /// The family name to build a Typeface from.
    /// </returns>
    public string AvaloniaFamilyFor(string font)
    {
        if (string.Equals(font, TerminalFontChoices.TrueType, StringComparison.Ordinal))
        {
            return RetroTerm.Desktop.Rendering.SystemFontRenderer.DefaultFontFamily;
        }

        if (font.StartsWith(TerminalFontChoices.FilePrefix, StringComparison.OrdinalIgnoreCase))
        {
            string? family = LoadedFamily(font.Substring(TerminalFontChoices.FilePrefix.Length).Trim(), out _);
            if (family != null)
            {
                return CollectionUri + "#" + family;
            }

            return RetroTerm.Desktop.Rendering.SystemFontRenderer.DefaultFontFamily;
        }

        return font;
    }

    /// <summary>
    /// Copies a font file into the fonts folder and offers it, refused by name when it cannot be
    /// read or is not monospaced. A file of the same name already there is replaced.
    /// </summary>
    /// <param name="path">
    /// The .ttf or .otf file.
    /// </param>
    /// <param name="stored">
    /// The name a connection stores it by ("file:" and the file name), when accepted.
    /// </param>
    /// <returns>
    /// Null when loaded, else why not.
    /// </returns>
    public string? TryLoadFile(string path, out string? stored)
    {
        stored = null;
        if (!IsFontFile(path))
        {
            return "\"" + Path.GetFileName(path) + "\" is not a .ttf or .otf font file";
        }

        if (!File.Exists(path))
        {
            return "\"" + path + "\" does not exist";
        }

        // Read it before copying, so a file that is no font, or not monospaced, is never kept.
        GlyphTypeface? typeface;
        try
        {
            using FileStream stream = File.OpenRead(path);
            if (!Register().TryAddGlyphTypeface(stream, out typeface) || typeface == null)
            {
                return "\"" + Path.GetFileName(path) + "\" could not be read as a font";
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is ArgumentException)
        {
            return "\"" + Path.GetFileName(path) + "\" could not be read (" + ex.Message + ")";
        }

        if (!IsMonospaced(new FontFamily(CollectionUri + "#" + typeface.FamilyName)))
        {
            return "\"" + Path.GetFileName(path) + "\" (" + typeface.FamilyName + ") is not monospaced (its letters are not all the same width), and a terminal needs equal cells";
        }

        string target = Path.Combine(_folder, Path.GetFileName(path));
        try
        {
            Directory.CreateDirectory(_folder);
            if (!string.Equals(Path.GetFullPath(path), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(path, target, overwrite: true);
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return "the font could not be copied to " + target + ": " + ex.Message;
        }

        stored = TerminalFontChoices.FilePrefix + Path.GetFileName(path);
        lock (_lock)
        {
            _loadedFamilies[stored] = typeface.FamilyName;
        }

        return null;
    }

    /// <summary>
    /// Whether a family draws every letter at the same width: "i" and "W" laid out at 20 pixels.
    /// </summary>
    /// <param name="family">
    /// The family.
    /// </param>
    /// <returns>
    /// True when monospaced.
    /// </returns>
    public static bool IsMonospaced(FontFamily family)
    {
        var typeface = new Typeface(family, FontStyle.Normal, FontWeight.Normal);

        // A family the font manager cannot find falls back to the default UI font, which would
        // be measured instead and answer for the wrong font.
        if (!Avalonia.Media.FontManager.Current.TryGetGlyphTypeface(typeface, out GlyphTypeface? glyphs) || glyphs == null)
        {
            return false;
        }

        double narrow = Width("i", typeface);
        double wide = Width("W", typeface);
        return narrow > 0 && Math.Abs(narrow - wide) < 0.01;
    }

    private static double Width(string text, Typeface typeface)
    {
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 20, Brushes.White);
        return formatted.WidthIncludingTrailingWhitespace;
    }

    private static bool IsFontFile(string path)
    {
        string extension = Path.GetExtension(path);
        return string.Equals(extension, ".ttf", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".otf", StringComparison.OrdinalIgnoreCase);
    }

    private static LoadedFontCollection Register()
    {
        lock (Collection)
        {
            if (!_registered)
            {
                Avalonia.Media.FontManager.Current.AddFontCollection(Collection);
                _registered = true;
            }
        }

        return Collection;
    }

    // The family inside a loaded file, reading the file from the fonts folder the first time.
    private string? LoadedFamily(string file, out string? problem)
    {
        problem = null;
        string stored = TerminalFontChoices.FilePrefix + file;
        lock (_lock)
        {
            if (_loadedFamilies.TryGetValue(stored, out string? known) && File.Exists(Path.Combine(_folder, file)))
            {
                return known;
            }
        }

        string path = Path.Combine(_folder, file);
        if (!File.Exists(path))
        {
            problem = "the font file " + path + " is gone";
            return null;
        }

        try
        {
            using FileStream stream = File.OpenRead(path);
            if (!Register().TryAddGlyphTypeface(stream, out GlyphTypeface? typeface) || typeface == null)
            {
                problem = "the font file " + path + " could not be read as a font";
                return null;
            }

            if (!IsMonospaced(new FontFamily(CollectionUri + "#" + typeface.FamilyName)))
            {
                problem = "the font in " + path + " is not monospaced";
                return null;
            }

            lock (_lock)
            {
                _loadedFamilies[stored] = typeface.FamilyName;
            }

            return typeface.FamilyName;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is ArgumentException)
        {
            problem = "the font file " + path + " could not be read (" + ex.Message + ")";
            return null;
        }
    }

    /// <summary>
    /// Whether Avalonia can look a family up by its name. The renderer draws a font by its name,
    /// and Avalonia 12 splits that name into a family and style words before the lookup; some
    /// installed names do not survive that (measured 30 November 2026 on this machine:
    /// "AniMe Matrix - MB_EN" throws FormatException out of Typeface.Normalize). Such a font
    /// cannot be drawn by name at all, so it is not offered, and asking for it says why.
    /// </summary>
    /// <param name="name">
    /// The family name the system reports.
    /// </param>
    /// <returns>
    /// True when Avalonia parses the name.
    /// </returns>
    private static bool CanBeNamed(string name)
    {
        if (name.IndexOf(',') >= 0 || name.IndexOf('#') >= 0)
        {
            return false;
        }

        try
        {
            Avalonia.Media.FontManager.Current.TryGetGlyphTypeface(new Typeface(new FontFamily(name)), out _);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static List<string> ListMonospaced()
    {
        var names = new List<string>();
        IFontCollection system = Avalonia.Media.FontManager.Current.SystemFonts;
        for (int i = 0; i < system.Count; i++)
        {
            string name = system[i].Name;
            if (names.Contains(name))
            {
                continue;
            }

            if (CanBeNamed(name) && IsMonospaced(system[i]))
            {
                names.Add(name);
            }
        }

        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }

    // RetroTerm's collection of loaded font files. FontCollectionBase holds the typefaces added
    // to it; all this class adds is its key.
    private sealed class LoadedFontCollection : FontCollectionBase
    {
        public override Uri Key => CollectionUri;
    }
}
