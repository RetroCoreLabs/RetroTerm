//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Desktop.Printing;

/// <summary>
/// One row of the Printed Files grid: a <see cref="PrintedFile"/> from Core, with the values the
/// grid binds to and sorts by. It decides nothing; the host, kind and time come from Core
/// (PrintedFileList).
/// </summary>
/// <param name="file">
/// The file.
/// </param>
public sealed class PrintedFileRow(PrintedFile file)
{
    /// <summary>
    /// Gets the file.
    /// </summary>
    public PrintedFile File { get; } = file ?? throw new ArgumentNullException(nameof(file));

    /// <summary>
    /// Gets the host, or a dash when the name does not say. Sorted by this.
    /// </summary>
    public string Host => File.SourceText;

    /// <summary>
    /// Gets the file name. Sorted by this.
    /// </summary>
    public string Name => File.Name;

    /// <summary>
    /// Gets the folder the file is in, for the row's tooltip.
    /// </summary>
    public string Path => File.Path;

    /// <summary>
    /// Gets the kind in one word. Sorted by this.
    /// </summary>
    public string Kind => File.KindText;

    /// <summary>
    /// Gets when it was printed. The Printed column sorts by this, not by the text.
    /// </summary>
    public DateTime Written => File.Written;

    /// <summary>
    /// Gets when it was printed, as shown.
    /// </summary>
    public string WrittenText => File.WrittenText;

    /// <summary>
    /// Gets the page count, or -1 when not known, so the Pages column sorts the unknown ones first.
    /// </summary>
    public int Pages => File.Pages ?? -1;

    /// <summary>
    /// Gets the page count as shown; empty when not known.
    /// </summary>
    public string PagesText => File.PagesText;

    /// <summary>
    /// Gets the size in bytes. The Size column sorts by this, not by the text.
    /// </summary>
    public long Bytes => File.Bytes;

    /// <summary>
    /// Gets the size as shown.
    /// </summary>
    public string SizeText => File.SizeText;

    /// <summary>
    /// Gets whether it is a printed screen (the badge's colour class).
    /// </summary>
    public bool IsScreen => File.Kind == PrintedFileKind.Screen;

    /// <summary>
    /// Gets whether it is a printer job (the badge's colour class).
    /// </summary>
    public bool IsJob => File.Kind == PrintedFileKind.Job;

    /// <summary>
    /// Gets whether it was cut short (the badge's warning colour class).
    /// </summary>
    public bool IsIncomplete => File.Kind == PrintedFileKind.Incomplete;

    /// <summary>
    /// Gets whether the name does not say what it is (the badge's quiet colour class).
    /// </summary>
    public bool IsOther => File.Kind == PrintedFileKind.Other;
}
