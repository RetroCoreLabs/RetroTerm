//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using RetroTerm.Desktop.Printing;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// Print preview (Ronny, 1 December 2026): the sheets of a print as they will come out of the
/// system printer, one picture each, drawn by the same code as the PDF (<see cref="PrintPreview"/>),
/// with Print and Cancel. Opened from View, Print Preview, from Preview in the Printed Files
/// window and from Preview in the after-print window.
/// </summary>
/// <remarks>
/// With no preview to show (a PDF made before this run of RetroTerm, see
/// <see cref="PrintPreview"/>), the window says so in words and Print still prints the file.
/// </remarks>
public sealed class PrintPreviewWindow : Window
{
    /// <summary>
    /// Pixels per point the sheets are drawn at: 96 pixels an inch, the size a screen shows as
    /// "100%".
    /// </summary>
    public const float PixelsPerPoint = 96f / 72f;

    private readonly Func<Task> _print;
    private readonly StackPanel _sheets;

    /// <summary>
    /// Builds the window.
    /// </summary>
    /// <param name="name">
    /// What is being printed, for the title and the text above the sheets: a file name, or
    /// "the screen".
    /// </param>
    /// <param name="preview">
    /// The sheets; null when there is no preview for this print.
    /// </param>
    /// <param name="print">
    /// What Print does; the window closes once it has started it.
    /// </param>
    public PrintPreviewWindow(string name, PrintPreview? preview, Func<Task> print)
    {
        ArgumentNullException.ThrowIfNull(name);
        _print = print ?? throw new ArgumentNullException(nameof(print));
        Title = "Print Preview - " + name;
        // A Letter sheet at 96 pixels an inch is 816 pixels wide; this leaves room for its grey
        // surround and the scroll bar.
        Width = 920;
        Height = 760;
        MinWidth = 420;
        MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");

        var root = new DockPanel { Margin = new Thickness(12) };

        string about = preview == null
            ? "No preview for " + name + ": it was not printed in this run of RetroTerm, and RetroTerm cannot read a PDF back. Print sends the file to the printer as it is."
            : name + ": " + preview.SheetCount.ToString(CultureInfo.InvariantCulture) + (preview.SheetCount == 1 ? " sheet" : " sheets")
                + (preview.Paper.TractorPaper ? " of tractor paper" : string.Empty) + ", as the printer will get them.";
        var text = new TextBlock { Name = "PreviewText", Text = about, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        text[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("PrimaryTextBrush");
        DockPanel.SetDock(text, global::Avalonia.Controls.Dock.Top);
        root.Children.Add(text);

        var printButton = new Button { Content = "Print", Name = "PrintButton", Classes = { "Primary" }, IsDefault = true };
        printButton.Click += (_, _) => DoPrint();
        var cancel = new Button { Content = "Cancel", Name = "CancelButton", Classes = { "Secondary" }, IsCancel = true };
        cancel.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        // The Windows order (UI style guide section 6): Print first, Cancel last.
        buttons.Children.Add(printButton);
        buttons.Children.Add(cancel);
        DockPanel.SetDock(buttons, global::Avalonia.Controls.Dock.Bottom);
        root.Children.Add(buttons);

        // The sheets, one under the other, at their real size on the screen; the scroll bars
        // show the rest. A grey surround so the white edge of each sheet shows.
        _sheets = new StackPanel { Name = "Sheets", Spacing = 16, Margin = new Thickness(16), HorizontalAlignment = HorizontalAlignment.Center };
        if (preview != null)
        {
            for (int i = 0; i < preview.SheetCount; i++)
            {
                using var png = new MemoryStream(preview.RenderPng(i, PixelsPerPoint));
                var bitmap = new Bitmap(png);
                _sheets.Children.Add(new Image
                {
                    Name = "Sheet" + (i + 1).ToString(CultureInfo.InvariantCulture),
                    Source = bitmap,
                    Width = bitmap.PixelSize.Width,
                    Height = bitmap.PixelSize.Height,
                    Stretch = Stretch.None,
                });
            }
        }

        var scroller = new ScrollViewer
        {
            Content = _sheets,
            HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Background = new SolidColorBrush(Color.FromRgb(0x80, 0x80, 0x80)),

            // With no sheets there is nothing to surround: the words above say why.
            IsVisible = preview != null,
        };
        root.Children.Add(scroller);
        Content = root;

        // Built in code, so no XAML registers the names: done here, so FindControl finds the
        // buttons by name as it does in every XAML window.
        RegisterNames(this);
    }

    /// <summary>
    /// Gets how many sheet pictures the window shows.
    /// </summary>
    public int SheetsShown => _sheets.Children.Count;

    /// <summary>
    /// Gets the print Print started, so a test can wait for it instead of sleeping.
    /// </summary>
    internal Task LastPrintForTesting { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Shows the preview of a print file: its sheets when it was printed in this run, else the
    /// words that say there is none. Print sends the file to the printer.
    /// </summary>
    /// <param name="path">
    /// The PDF.
    /// </param>
    /// <param name="actions">
    /// What Print does.
    /// </param>
    /// <param name="owner">
    /// The window it belongs to, or null.
    /// </param>
    /// <returns>
    /// The window, shown.
    /// </returns>
    public static PrintPreviewWindow ShowForFile(string path, IPrintedFileActions actions, Window? owner)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(actions);
        var window = new PrintPreviewWindow(Path.GetFileName(path), PrintPreviews.Find(path), () => actions.PrintAsync(path));
        if (owner != null)
        {
            window.Show(owner);
        }
        else
        {
            window.Show();
        }

        return window;
    }

    private void DoPrint()
    {
        LastPrintForTesting = _print();
        Close();
    }

    // Registers every named control under the window in a name scope of its own.
    private static void RegisterNames(Window window)
    {
        var scope = new NameScope();
        NameScope.SetNameScope(window, scope);
        var pending = new System.Collections.Generic.List<ILogical> { (ILogical)window.Content! };
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i] is StyledElement element && !string.IsNullOrEmpty(element.Name))
            {
                scope.Register(element.Name, element);
            }

            var children = pending[i].LogicalChildren;
            for (int c = 0; c < children.Count; c++)
            {
                pending.Add(children[c]);
            }
        }

        scope.Complete();
    }
}
