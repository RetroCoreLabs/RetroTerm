//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;

using RetroTerm.Core.Terminal.Printing;

using SkiaSharp;

namespace RetroTerm.Desktop.Printing;

/// <summary>
/// The sheets of a print as they will come out of the printer, drawn into bitmaps for the print
/// preview window (Ronny, 1 December 2026).
/// </summary>
/// <remarks>
/// <para><b>The same drawing as the PDF, not a copy of it</b></para>
/// The sheets are the ones the PDF is written from (<see cref="PdfPrintJobOutput.Sheets"/>, the
/// lines-per-page split included), and each is drawn by the very method that draws the PDF page:
/// <see cref="PdfPrintSink.Draw"/> for plain paper and <see cref="TractorPaper.Draw"/> for tractor
/// paper, with the sheet sizes from the same places. Only the canvas differs: a bitmap here, a
/// PDF page there.
///
/// <para><b>What it cannot show</b></para>
/// The preview is made from the print's lines, not read back from the PDF file; RetroTerm has no
/// PDF reader. So a PDF made before this run of RetroTerm, or by another program, has no preview
/// (<see cref="PrintPreviews.Find"/> answers null), and the windows say so.
/// </remarks>
public sealed class PrintPreview
{
    private readonly List<IReadOnlyList<string>> _sheets;
    private readonly List<DotPicture?>? _pictures;

    /// <summary>
    /// Creates the preview of some sheets.
    /// </summary>
    /// <param name="sheets">
    /// The sheets, each a list of lines, as the PDF is written from them.
    /// </param>
    /// <param name="paper">
    /// The paper they are printed on.
    /// </param>
    public PrintPreview(List<IReadOnlyList<string>> sheets, PdfPaperOptions paper)
        : this(sheets, paper, null)
    {
    }

    /// <summary>
    /// Creates the preview of some sheets, some of which carry a printer's dot picture.
    /// </summary>
    /// <param name="sheets">
    /// The sheets, each a list of lines, as the PDF is written from them.
    /// </param>
    /// <param name="paper">
    /// The paper they are printed on.
    /// </param>
    /// <param name="pictures">
    /// One entry per sheet, null where a sheet has no picture; or null when none has one.
    /// </param>
    public PrintPreview(List<IReadOnlyList<string>> sheets, PdfPaperOptions paper, List<DotPicture?>? pictures)
    {
        _sheets = sheets ?? throw new ArgumentNullException(nameof(sheets));
        Paper = paper ?? throw new ArgumentNullException(nameof(paper));
        _pictures = pictures;
    }

    /// <summary>
    /// Gets the paper the sheets are printed on.
    /// </summary>
    public PdfPaperOptions Paper { get; }

    /// <summary>
    /// Gets how many sheets the print has.
    /// </summary>
    public int SheetCount => _sheets.Count;

    /// <summary>
    /// The preview of a job, on the paper given.
    /// </summary>
    /// <param name="job">
    /// The job, for example a printed screen (ScreenPrint.BuildJob).
    /// </param>
    /// <param name="paper">
    /// The paper.
    /// </param>
    /// <returns>
    /// The preview.
    /// </returns>
    public static PrintPreview For(PrintJob job, PdfPaperOptions paper)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(paper);
        return new PrintPreview(PdfPrintJobOutput.Sheets(job, paper.LinesPerPage), paper,
            PdfPrintJobOutput.SheetPictures(job, paper.LinesPerPage));
    }

    /// <summary>
    /// The lines of one sheet as they are drawn. On plain paper an empty sheet (one the host
    /// ejected with nothing on it) has one empty line, as PdfPrintJobOutput.WritePdf gives it one
    /// to keep the sheet; tractor paper draws the sheet as it is, as WritePdf does.
    /// </summary>
    /// <param name="sheet">
    /// The sheet, from 0.
    /// </param>
    /// <returns>
    /// The lines.
    /// </returns>
    public IReadOnlyList<string> Lines(int sheet)
    {
        IReadOnlyList<string> lines = _sheets[sheet];
        return lines.Count == 0 && !Paper.TractorPaper ? new[] { string.Empty } : lines;
    }

    /// <summary>
    /// The size of one sheet in points (1/72 inch), as the PDF page has it.
    /// </summary>
    /// <param name="sheet">
    /// The sheet, from 0.
    /// </param>
    /// <returns>
    /// The width and height.
    /// </returns>
    public (float Width, float Height) SheetSize(int sheet)
    {
        IReadOnlyList<string> lines = Lines(sheet);
        return Paper.TractorPaper
            ? TractorSize(sheet, lines)
            : SizeWithPicture(sheet, lines);
    }

    /// <summary>
    /// Draws one sheet into a bitmap.
    /// </summary>
    /// <param name="sheet">
    /// The sheet, from 0.
    /// </param>
    /// <param name="pixelsPerPoint">
    /// The scale: 1 gives 72 pixels an inch.
    /// </param>
    /// <returns>
    /// The bitmap; the caller disposes it.
    /// </returns>
    public SKBitmap Render(int sheet, float pixelsPerPoint)
    {
        if (pixelsPerPoint <= 0) throw new ArgumentOutOfRangeException(nameof(pixelsPerPoint), "the scale must be above 0");
        (float width, float height) = SheetSize(sheet);
        var bitmap = new SKBitmap((int)Math.Ceiling(width * pixelsPerPoint), (int)Math.Ceiling(height * pixelsPerPoint));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        canvas.Scale(pixelsPerPoint);
        List<SKBitmap> pictures = Pictures(sheet);
        try
        {
            if (Paper.TractorPaper)
            {
                TractorPaper.Draw(canvas, width, height, Lines(sheet), Paper.TractorColour, pictures.Count > 0 ? pictures[0] : null);
            }
            else
            {
                PdfPrintSink.Draw(canvas, pictures, Lines(sheet));
            }
        }
        finally
        {
            for (int i = 0; i < pictures.Count; i++) pictures[i].Dispose();
        }

        canvas.Flush();
        return bitmap;
    }

    // The sheet's dot picture as the PDF draws it (PdfPrintSink.ToBitmap), or none. The caller
    // disposes the bitmaps.
    private List<SKBitmap> Pictures(int sheet)
    {
        var list = new List<SKBitmap>();
        DotPicture? picture = _pictures != null && sheet < _pictures.Count ? _pictures[sheet] : null;
        if (picture != null)
        {
            SKBitmap? bitmap = PdfPrintSink.ToBitmap(picture);
            if (bitmap != null) list.Add(bitmap);
        }

        return list;
    }

    // The tractor sheet's size, grown to the sheet's picture when it has one.
    private (float Width, float Height) TractorSize(int sheet, IReadOnlyList<string> lines)
    {
        List<SKBitmap> pictures = Pictures(sheet);
        try
        {
            return TractorPaper.SheetSize(lines, pictures.Count > 0 ? pictures[0] : null);
        }
        finally
        {
            for (int i = 0; i < pictures.Count; i++) pictures[i].Dispose();
        }
    }

    private (float Width, float Height) SizeWithPicture(int sheet, IReadOnlyList<string> lines)
    {
        List<SKBitmap> pictures = Pictures(sheet);
        try
        {
            return PdfPrintSink.SheetSize(pictures, lines, PdfPrintSink.DefaultPageWidth, PdfPrintSink.DefaultPageHeight);
        }
        finally
        {
            for (int i = 0; i < pictures.Count; i++) pictures[i].Dispose();
        }
    }

    /// <summary>
    /// Draws one sheet as PNG bytes, for the preview window's image.
    /// </summary>
    /// <param name="sheet">
    /// The sheet, from 0.
    /// </param>
    /// <param name="pixelsPerPoint">
    /// The scale: 1 gives 72 pixels an inch.
    /// </param>
    /// <returns>
    /// The PNG.
    /// </returns>
    public byte[] RenderPng(int sheet, float pixelsPerPoint)
    {
        using SKBitmap bitmap = Render(sheet, pixelsPerPoint);
        using var stream = new MemoryStream();
        bitmap.Encode(stream, SKEncodedImageFormat.Png, 100);
        return stream.ToArray();
    }
}

/// <summary>
/// The previews of the PDFs written in this run of RetroTerm, by full path, so the Printed Files
/// and after-print windows can show one for a file.
/// </summary>
/// <remarks>
/// Kept in memory only, and only the last <see cref="Capacity"/>: a preview is the print's lines,
/// a few kilobytes each. Thread-safe: PDFs are written on session threads, previews asked for on
/// the UI thread.
/// </remarks>
public static class PrintPreviews
{
    /// <summary>
    /// How many previews are kept; the oldest goes first.
    /// </summary>
    public const int Capacity = 100;

    private static readonly object s_lock = new object();
    private static readonly Dictionary<string, PrintPreview> s_byPath = new Dictionary<string, PrintPreview>(StringComparer.OrdinalIgnoreCase);
    private static readonly Queue<string> s_order = new Queue<string>();

    /// <summary>
    /// Keeps the preview of a PDF just written.
    /// </summary>
    /// <param name="path">
    /// The PDF.
    /// </param>
    /// <param name="preview">
    /// Its preview.
    /// </param>
    public static void Remember(string path, PrintPreview preview)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(preview);
        string key = Path.GetFullPath(path);
        lock (s_lock)
        {
            if (!s_byPath.ContainsKey(key))
            {
                s_order.Enqueue(key);
            }

            s_byPath[key] = preview;
            while (s_order.Count > Capacity)
            {
                s_byPath.Remove(s_order.Dequeue());
            }
        }
    }

    /// <summary>
    /// The preview of a PDF written in this run, or null for any other file.
    /// </summary>
    /// <param name="path">
    /// The PDF.
    /// </param>
    /// <returns>
    /// The preview, or null.
    /// </returns>
    public static PrintPreview? Find(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        string key = Path.GetFullPath(path);
        lock (s_lock)
        {
            return s_byPath.TryGetValue(key, out PrintPreview? preview) ? preview : null;
        }
    }
}
